using ErrorOr;
using Kuroe.FlowDescription.Compilation.Contract;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.Host.FlowIntegration.Library.FileSystem.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.FlowIntegration.Library;

/// <summary>运行期的流程来源库。流程文件是授权来源，落盘交给 <see cref="IFlowStore"/>。
/// 流程文件集聚合为一份描述并做语言校验，目标编译由流程实现承担。</summary>
public sealed class FlowLibrary : IFlowLibrary
{
    private readonly IFlowStore _store;
    private readonly IFlowSemanticCompiler _compiler;
    private readonly Lock _gate = new();
    private FlowLibraryState _state;

    private FlowLibrary(
        IFlowStore store,
        IFlowSemanticCompiler compiler,
        FlowLibraryState state)
    {
        _store = store;
        _compiler = compiler;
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

    /// <summary>从流程文件存储读取全部流程文件并做语言校验。按流程隔离失败，文件读取与文档级校验失败时返回全部错误。</summary>
    public static ErrorOr<FlowLibrary> Create(
        IFlowStore store,
        IFlowSemanticCompiler compiler)
    {
        ErrorOr<FlowFileSet?> loaded = store.Load();
        if (loaded.IsError)
        {
            return loaded.ErrorsOrEmptyList;
        }

        FlowLibrary library = new(
            store,
            compiler,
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

    /// <summary>不可用流程：流程名与语言校验错误，按文件顺序。</summary>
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
        ErrorOr<FlowDescriptionValidation.Result> compiled =
            FlowDescriptionValidation.Validate(document, _compiler);
        if (compiled.IsError)
        {
            return compiled.ErrorsOrEmptyList;
        }

        if (imported is not null)
        {
            List<Error> rejected = ImportErrors(compiled.Value, imported, previous);
            if (rejected.Count > 0)
            {
                return rejected;
            }
        }

        return new FlowLibraryState(files, document, compiled.Value.Available, compiled.Value.Failures);
    }

    private static FlowDescriptionSet Aggregate(FlowFileSet files) =>
        new(
            [.. files.Files.SelectMany(file => file.Nodes)],
            [.. files.Files.SelectMany(file => file.Flows)]);

    /// <summary>导入校验：导入的流程必须可用，节点文件不能使原本可用的流程变为不可用。</summary>
    private static List<Error> ImportErrors(
        FlowDescriptionValidation.Result compiled,
        FlowSourceFile imported,
        FlowLibraryState? previous)
    {
        List<Error> errors = [];
        if (imported.Kind == FlowFileKind.Flows)
        {
            HashSet<FlowName> available = [.. compiled.Available];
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

        HashSet<FlowName> before = [.. previous.Available];
        HashSet<FlowName> after = [.. compiled.Available];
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
        List<FlowImportChange> changes =
        [
            new(
                before is null ? FlowImportChangeAction.Add : FlowImportChangeAction.Replace,
                FlowImportChangeKind.File,
                file.DisplayPath),
        ];
        if (before is not null)
        {
            changes.AddRange(Removed(before.Flows, file.Flows, flow => NameOf(flow).Value, FlowImportChangeKind.Flow));
            changes.AddRange(Removed(before.Nodes, file.Nodes, node => node.Name, FlowImportChangeKind.Node));
        }

        changes.AddRange(file.Flows.Select(flow => new FlowImportChange(
            before is not null && ContainsFlow(before, flow)
                ? FlowImportChangeAction.Replace
                : FlowImportChangeAction.Add,
            FlowImportChangeKind.Flow,
            NameOf(flow).Value)));
        changes.AddRange(file.Nodes.Select(node => new FlowImportChange(
            before is not null && before.Nodes.Any(existing => existing.Name == node.Name)
                ? FlowImportChangeAction.Replace
                : FlowImportChangeAction.Add,
            FlowImportChangeKind.Node,
            node.Name)));

        return new FlowImport(
            file.Path,
            [.. file.Flows.Select(NameOf)],
            [.. file.Nodes.Select(node => node.Name)],
            changes);
    }

    private static IEnumerable<FlowImportChange> Removed<T>(
        IReadOnlyList<T> before,
        IReadOnlyList<T> after,
        Func<T, string> key,
        FlowImportChangeKind kind)
    {
        HashSet<string> remaining = [.. after.Select(key)];

        return before
            .Select(key)
            .Where(name => !remaining.Contains(name))
            .Select(name => new FlowImportChange(FlowImportChangeAction.Remove, kind, name));
    }

    private static bool ContainsFlow(FlowSourceFile file, FlowEntry flow) =>
        file.Flows.Any(existing => NameOf(existing) == NameOf(flow));

    private static FlowName NameOf(FlowEntry flow) =>
        FlowName.Create(flow.Name) is { IsError: false } name
            ? name.Value
            : new FlowName(flow.Name.Trim());
}