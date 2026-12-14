using ErrorOr;
using Kuroe.Flow.Library.FileSystem;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Library;

/// <summary>运行期的流程模板库。流程文件是授权来源，编译结果是运行期来源，落盘交给 <see cref="FlowStore"/>。
/// 流程文件集聚合为一份描述，查询与快照由组合组件提供。</summary>
public sealed class FlowLibrary : IFlowLibrary
{
    private readonly FlowStore _store;
    private readonly IFlowCompiler _compiler;
    private readonly bool _tolerateFailures;
    private readonly Lock _gate = new();
    private FlowLibraryState _state;

    private FlowLibrary(
        FlowStore store,
        IFlowCompiler compiler,
        bool tolerateFailures,
        FlowLibraryState state)
    {
        _store = store;
        _compiler = compiler;
        _tolerateFailures = tolerateFailures;
        _state = state;
    }

    /// <summary>当前状态，读取方一次取得一致视图。</summary>
    internal FlowLibraryState Current
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    /// <summary>从流程文件存储读取全部流程文件并编译。严格模式任一条流程不合法时返回全部错误，宽容模式保留失败流程。</summary>
    public static ErrorOr<FlowLibrary> Create(
        FlowStore store,
        IFlowCompiler compiler,
        bool tolerateFailures)
    {
        ErrorOr<FlowFileSet?> loaded = store.Load();
        if (loaded.IsError)
        {
            return loaded.ErrorsOrEmptyList;
        }

        FlowLibrary library = new(
            store,
            compiler,
            tolerateFailures,
            new FlowLibraryState(FlowFileSet.Empty, new FlowDescriptionSet([], []), [], []));
        ErrorOr<FlowLibraryState> state = library.Build(loaded.Value ?? FlowFileSet.Empty, null, null);
        if (state.IsError)
        {
            return state.ErrorsOrEmptyList;
        }

        library._state = state.Value;

        return library;
    }

    /// <summary>当前流程描述文档，未经编译选择裁剪。</summary>
    public FlowDescriptionSet Document => Current.Document;

    /// <summary>不可用流程：流程名与编译错误，按文件顺序。</summary>
    public IReadOnlyList<FlowFailure> Failures => Current.Failures;

    /// <summary>安装节点库或流程文件：先装配候选文件集，通过后写入并替换状态。</summary>
    public ErrorOr<FlowImport> Import(string source)
    {
        ErrorOr<FlowFileInstall> install = _store.ReadInstallSource(source);
        if (install.IsError)
        {
            return install.ErrorsOrEmptyList;
        }

        return Install(install.Value);
    }

    /// <summary>从配置目录内的相对路径与文本安装：先装配候选文件集，通过后写入并替换状态。</summary>
    public ErrorOr<FlowImport> ImportText(string relativePath, string text)
    {
        ErrorOr<FlowFileInstall> install = _store.ReadInstallText(relativePath, text);
        if (install.IsError)
        {
            return install.ErrorsOrEmptyList;
        }

        return Install(install.Value);
    }

    private ErrorOr<FlowImport> Install(FlowFileInstall install)
    {
        lock (_gate)
        {
            ErrorOr<FlowFileSet?> loaded = _store.Load(install.File.Path);
            if (loaded.IsError)
            {
                return loaded.ErrorsOrEmptyList;
            }

            FlowSourceFile file = install.File;
            FlowFileSet files = (loaded.Value ?? FlowFileSet.Empty).Replace(file);
            ErrorOr<FlowLibraryState> built = Build(files, file, _state);
            if (built.IsError)
            {
                return built.ErrorsOrEmptyList;
            }

            if (!install.InPlace)
            {
                ErrorOr<Success> written = _store.Write(file.Path, install.Text);
                if (written.IsError)
                {
                    return written.ErrorsOrEmptyList;
                }
            }

            FlowLibraryState previous = _state;
            _state = built.Value;

            return Imported(file, previous);
        }
    }

    /// <summary>重新读取全部流程文件。失败时保留当前状态。</summary>
    public ErrorOr<Success> Reload()
    {
        lock (_gate)
        {
            ErrorOr<FlowFileSet?> loaded = _store.Load();
            if (loaded.IsError)
            {
                return loaded.ErrorsOrEmptyList;
            }

            ErrorOr<FlowLibraryState> built = Build(loaded.Value ?? FlowFileSet.Empty, null, null);
            if (built.IsError)
            {
                return built.ErrorsOrEmptyList;
            }

            _state = built.Value;

            return Result.Success;
        }
    }

    private ErrorOr<FlowLibraryState> Build(
        FlowFileSet files,
        FlowSourceFile? imported,
        FlowLibraryState? previous)
    {
        List<Error> conflicts = FlowFileConflicts.Check(files);
        if (conflicts.Count > 0)
        {
            return conflicts;
        }

        FlowDescriptionSet document = Aggregate(files);
        ErrorOr<FlowSetCompilation.CompileResult> compiled =
            FlowSetCompilation.Compile(document, _compiler);
        if (compiled.IsError)
        {
            return compiled.ErrorsOrEmptyList;
        }

        if (!_tolerateFailures && compiled.Value.Failures.Count > 0)
        {
            return [.. compiled.Value.Failures.SelectMany(failure => failure.Errors)];
        }

        if (imported is not null)
        {
            List<Error> rejected = ImportErrors(compiled.Value, imported, previous);
            if (rejected.Count > 0)
            {
                return rejected;
            }
        }

        return new FlowLibraryState(files, document, compiled.Value.Flows, compiled.Value.Failures);
    }

    private static FlowDescriptionSet Aggregate(FlowFileSet files) =>
        new(
            [.. files.Files.SelectMany(file => file.Nodes)],
            [.. files.Files.SelectMany(file => file.Flows)]);

    /// <summary>导入校验：导入的流程必须可用，节点文件不能使原本可用的流程变为不可用。</summary>
    private static List<Error> ImportErrors(
        FlowSetCompilation.CompileResult compiled,
        FlowSourceFile imported,
        FlowLibraryState? previous)
    {
        List<Error> errors = [];
        if (imported.Kind == FlowFileKind.Flows)
        {
            HashSet<FlowName> available = [.. compiled.Flows.Select(flow => flow.Definition.Name)];
            foreach (FlowEntry flow in imported.Flows)
            {
                FlowName name = NameOf(flow);
                if (available.Contains(name))
                {
                    continue;
                }

                FlowFailure? failure = compiled.Failures.FirstOrDefault(candidate => candidate.Name == name);
                if (failure is null)
                {
                    errors.Add(Error.Validation(
                        FlowErrorCodes.FlowAssembly,
                        $"导入的流程 {name} 不可用。"));
                }
                else
                {
                    errors.AddRange(failure.Errors);
                }
            }

            return errors;
        }

        if (previous is null)
        {
            return errors;
        }

        HashSet<FlowName> before = [.. previous.Compiled.Select(flow => flow.Definition.Name)];
        HashSet<FlowName> after = [.. compiled.Flows.Select(flow => flow.Definition.Name)];
        foreach (FlowName name in before.Where(name => !after.Contains(name)))
        {
            FlowFailure? failure = compiled.Failures.FirstOrDefault(candidate => candidate.Name == name);
            if (failure is null)
            {
                errors.Add(Error.Validation(
                    FlowErrorCodes.FlowAssembly,
                    $"节点文件使流程 {name} 不可用。"));
            }
            else
            {
                errors.AddRange(failure.Errors);
            }
        }

        return errors;
    }

    private static FlowImport Imported(FlowSourceFile file, FlowLibraryState previous)
    {
        FlowSourceFile? before = previous.Files.Find(file.Path);
        List<string> notes =
        [
            before is null ? $"新增文件 {file.DisplayPath}" : $"覆盖文件 {file.DisplayPath}",
        ];
        if (before is not null)
        {
            notes.AddRange(Removed(before.Flows, file.Flows, flow => NameOf(flow).Value, "流程"));
            notes.AddRange(Removed(before.Nodes, file.Nodes, node => node.Name, "节点"));
        }

        notes.AddRange(file.Flows.Select(flow =>
            before is not null && ContainsFlow(before, flow)
                ? $"覆盖流程 {NameOf(flow)}"
                : $"新增流程 {NameOf(flow)}"));
        notes.AddRange(file.Nodes.Select(node =>
            before is not null && before.Nodes.Any(existing => existing.Name == node.Name)
                ? $"覆盖节点 {node.Name}"
                : $"新增节点 {node.Name}"));

        return new FlowImport(
            file.Path,
            [.. file.Flows.Select(NameOf)],
            [.. file.Nodes.Select(node => node.Name)],
            notes);
    }

    private static IEnumerable<string> Removed<T>(
        IReadOnlyList<T> before,
        IReadOnlyList<T> after,
        Func<T, string> key,
        string kind)
    {
        HashSet<string> remaining = [.. after.Select(key)];

        return before
            .Select(key)
            .Where(name => !remaining.Contains(name))
            .Select(name => $"移除{kind} {name}");
    }

    private static bool ContainsFlow(FlowSourceFile file, FlowEntry flow) =>
        file.Flows.Any(existing => NameOf(existing) == NameOf(flow));

    private static FlowName NameOf(FlowEntry flow) =>
        FlowName.Create(flow.Name) is { IsError: false } name
            ? name.Value
            : new FlowName(flow.Name.Trim());
}