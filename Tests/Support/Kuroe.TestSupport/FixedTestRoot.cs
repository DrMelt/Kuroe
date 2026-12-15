namespace Kuroe.TestSupport;

/// <summary>测试用的固定根路径：同一名字每次都得到同一目录，不同测试类各用自己的名字而彼此独立。</summary>
public static class FixedTestRoot
{
    /// <summary>临时目录下的固定根目录。</summary>
    /// <param name="name">根目录名，取测试类的职责名。</param>
    public static string Of(string name) =>
        Path.GetFullPath(Path.Combine(Path.GetTempPath(), "kuroe-tests", name));

    /// <summary>固定根目录下的路径。</summary>
    /// <param name="name">根目录名，取测试类的职责名。</param>
    /// <param name="segments">根目录下的路径段。</param>
    public static string Of(string name, params string[] segments) =>
        Path.Combine([Of(name), .. segments]);

    /// <summary>清空并重建固定根目录，供使用真实磁盘的适配测试使用。</summary>
    /// <param name="name">根目录名，取测试类的职责名。</param>
    public static string Reset(string name)
    {
        string root = Of(name);
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }

        Directory.CreateDirectory(root);

        return root;
    }

    /// <summary>删除固定根目录，收尾不再上报失败。</summary>
    /// <param name="name">根目录名，取测试类的职责名。</param>
    public static void Remove(string name)
    {
        string root = Of(name);
        try
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
        catch (IOException)
        {
            // 固定根目录可能已被清理或占用，收尾不再上报
        }
    }
}
