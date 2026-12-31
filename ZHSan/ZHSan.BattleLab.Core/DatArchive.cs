using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace BattleLab;

/// <summary>
/// 存档/数据 .dat 读取器。
/// 游戏导出的 CommonData.dat 与剧本 *.dat 实际是 ZIP（每个条目一份 JSON，UTF-8 带 BOM、允许尾逗号），
/// 这里统一解开并做容错解析；若传入的是未压缩的 .json 也照样能读。
/// </summary>
public static class DatArchive
{
    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
        MaxDepth = 64
    };

    /// <summary>
    /// 读取指定条目并解析为 JSON 文档（调用方负责 Dispose）
    /// </summary>
    public static JsonDocument ReadJson(string datPath, string entryName)
    {
        return JsonDocument.Parse(ReadEntryText(datPath, entryName), DocumentOptions);
    }

    /// <summary>
    /// 读取指定条目原文
    /// </summary>
    public static string ReadEntryText(string datPath, string entryName)
    {
        if (string.IsNullOrWhiteSpace(datPath)) throw new ArgumentException("数据文件路径为空");
        if (!File.Exists(datPath)) throw new FileNotFoundException($"找不到数据文件：{datPath}");

        if (!IsArchive(datPath))
        {
            // 直接给的就是 JSON 文件（例如 Content/Data/Common/CommonData.json 之外的单项导出）
            return File.ReadAllText(datPath, Encoding.UTF8);
        }

        using ZipArchive archive = ZipFile.OpenRead(datPath);
        ZipArchiveEntry entry = FindEntry(archive, entryName)
            ?? throw new InvalidDataException(
                $"{Path.GetFileName(datPath)} 中缺少 {entryName}，现有条目：{DescribeEntries(archive)}");

        using Stream stream = entry.Open();
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// 判断文件是否为 ZIP 归档（前两字节 PK）
    /// </summary>
    public static bool IsArchive(string path)
    {
        using FileStream stream = File.OpenRead(path);
        int first = stream.ReadByte();
        int second = stream.ReadByte();
        return first == 'P' && second == 'K';
    }

    /// <summary>
    /// 列出归档内的条目名（用于报错提示与自检）
    /// </summary>
    public static IReadOnlyList<string> ListEntries(string path)
    {
        if (!IsArchive(path)) return new[] { Path.GetFileName(path) };
        using ZipArchive archive = ZipFile.OpenRead(path);
        return archive.Entries.Select(x => x.FullName).ToList();
    }

    private static ZipArchiveEntry FindEntry(ZipArchive archive, string entryName)
    {
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string name = entry.FullName;
            if (string.Equals(name, entryName, StringComparison.OrdinalIgnoreCase)) return entry;
            // 兼容数据被放在子目录里的归档（如 Scenario/194QXGJ/Persons.json）
            if (name.EndsWith("/" + entryName, StringComparison.OrdinalIgnoreCase)) return entry;
        }
        return null;
    }

    private static string DescribeEntries(ZipArchive archive)
    {
        var names = archive.Entries.Select(x => x.FullName).ToList();
        const int limit = 12;
        return names.Count <= limit
            ? string.Join(", ", names)
            : string.Join(", ", names.Take(limit)) + $" …（共 {names.Count} 项）";
    }
}
