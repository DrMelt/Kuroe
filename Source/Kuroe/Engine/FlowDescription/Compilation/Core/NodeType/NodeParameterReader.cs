using Kuroe.FlowDescription.Description.Contract.Reporting;
using System.Globalization;
using ErrorOr;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;

namespace Kuroe.FlowDescription.Compilation.NodeType;

/// <summary>参数字段的描述读取：按类型字段表检查未知字段与值形状，再建出类型实例。
/// 字段属于哪个类型只由类型描述说明，本层不按字段名做任何判断。</summary>
static class NodeParameterReader
{
    /// <summary>读出参数段。未知字段与形状不符经 <paramref name="fail"/> 报出，有错误时返回空。</summary>
    public static INodeType? Read(
        INodeTypeDescription description,
        NodeParameters parameters,
        NodeScope scope,
        NodeLabel node,
        ValidationErrorHandler fail)
    {
        List<Error> errors = [];
        void Report(string message) => errors.Add(scope.Node(node.Value, message));
        IReadOnlyDictionary<string, FlowValue> values = parameters.Values;

        foreach (string name in values.Keys.Where(name => description.Fields.All(field => field.Name != name)))
        {
            Report($"字段 {name} 不属于 {description.Kind.Value} 节点。");
        }

        INodeType type = description.Read(new Reader(values, Report), Report);

        if (errors.Count > 0)
        {
            fail(errors[0]);
            foreach (Error error in errors.Skip(1))
            {
                fail(error);
            }

            return null;
        }

        return type;
    }

    /// <summary>一轮取值的读侧：按字段名取，形状不符经校验错误出口报出，缺失取安全默认。</summary>
    private sealed class Reader(IReadOnlyDictionary<string, FlowValue> values, ValidationMessageHandler fail) : IParameterReader
    {
        public bool Has(string name) =>
            values.TryGetValue(name, out FlowValue? value) && value is not FlowValue.Null;

        public string? Text(string name)
        {
            if (!values.TryGetValue(name, out FlowValue? value) || value is FlowValue.Null)
            {
                return null;
            }

            if (value is FlowValue.Text text)
            {
                return text.Value;
            }

            fail($"字段 {name} 必须是文本。");

            return null;
        }

        public IReadOnlyList<string> Texts(string name)
        {
            if (!values.TryGetValue(name, out FlowValue? value) || value is FlowValue.Null)
            {
                return [];
            }

            if (value is not FlowValue.Array array)
            {
                fail($"字段 {name} 必须是文本数组。");

                return [];
            }

            List<string> texts = [];
            foreach (FlowValue item in array.Items)
            {
                if (item is FlowValue.Text text)
                {
                    texts.Add(text.Value);
                }
                else
                {
                    fail($"字段 {name} 的元素必须是文本。");
                }
            }

            return texts;
        }

        public int? GetInt32(string name)
        {
            if (!values.TryGetValue(name, out FlowValue? value) || value is FlowValue.Null)
            {
                return null;
            }

            if (value is FlowValue.Number number
                && int.TryParse(number.Raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                return parsed;
            }

            fail($"字段 {name} 必须是整数。");

            return null;
        }

        public long? GetInt64(string name)
        {
            if (!values.TryGetValue(name, out FlowValue? value) || value is FlowValue.Null)
            {
                return null;
            }

            if (value is FlowValue.Number number
                && long.TryParse(number.Raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed))
            {
                return parsed;
            }

            fail($"字段 {name} 必须是整数。");

            return null;
        }

        public bool? GetBoolean(string name)
        {
            if (!values.TryGetValue(name, out FlowValue? value) || value is FlowValue.Null)
            {
                return null;
            }

            if (value is FlowValue.Bool boolean)
            {
                return boolean.Value;
            }

            fail($"字段 {name} 必须是布尔值。");

            return null;
        }

        public IReadOnlyDictionary<string, string> Mappings(string name)
        {
            if (!values.TryGetValue(name, out FlowValue? value) || value is FlowValue.Null)
            {
                return new Dictionary<string, string>();
            }

            if (value is not FlowValue.Map map)
            {
                fail($"字段 {name} 必须是文本对象。");

                return new Dictionary<string, string>();
            }

            Dictionary<string, string> result = [];
            foreach ((string key, FlowValue member) in map.Members)
            {
                if (string.IsNullOrWhiteSpace(key))
                {
                    fail($"字段 {name} 的键不能为空。");
                    continue;
                }

                if (member is not FlowValue.Text text || string.IsNullOrWhiteSpace(text.Value))
                {
                    fail($"字段 {name} 的成员 {key} 必须是非空文本。");
                    continue;
                }

                result[key] = text.Value;
            }

            return result;
        }

        public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> MappingMaps(string name)
        {
            if (!values.TryGetValue(name, out FlowValue? value) || value is FlowValue.Null)
            {
                return new Dictionary<string, IReadOnlyDictionary<string, string>>();
            }

            if (value is not FlowValue.Map outer)
            {
                fail($"字段 {name} 必须是对象。");

                return new Dictionary<string, IReadOnlyDictionary<string, string>>();
            }

            Dictionary<string, IReadOnlyDictionary<string, string>> result = [];
            foreach ((string key, FlowValue member) in outer.Members)
            {
                if (string.IsNullOrWhiteSpace(key) || member is not FlowValue.Map map)
                {
                    fail($"字段 {name} 的成员 {key} 必须是文本对象。");
                    continue;
                }

                Dictionary<string, string> inner = [];
                foreach ((string innerKey, FlowValue innerValue) in map.Members)
                {
                    if (string.IsNullOrWhiteSpace(innerKey)
                        || innerValue is not FlowValue.Text text
                        || string.IsNullOrWhiteSpace(text.Value))
                    {
                        fail($"字段 {name} 的成员 {key}.{innerKey} 必须是非空文本。");
                        continue;
                    }

                    inner[innerKey] = text.Value;
                }

                result[key] = inner;
            }

            return result;
        }
    }
}