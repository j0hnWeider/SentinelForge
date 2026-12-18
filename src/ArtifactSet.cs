using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SentinelForge;

internal sealed partial class ArtifactSet
{
    // Use the same portable names and ordering on Linux and Windows.
    private const int MaxFiles = 4096;
    private readonly SortedDictionary<string, string> entries = new(StringComparer.Ordinal);
    private readonly HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);

    [GeneratedRegex(@"\A[A-Za-z0-9_][A-Za-z0-9_.-]{0,119}\z")]
    private static partial Regex PortableName();

    [GeneratedRegex(@"\A(?:CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(?:\.|\z)", RegexOptions.IgnoreCase)]
    private static partial Regex DeviceName();

    private void ValidateName(string name)
    {
        if (names.Count >= MaxFiles || !PortableName().IsMatch(name) ||
            name.EndsWith('.') || DeviceName().IsMatch(name) || !names.Add(name))
            throw new InvalidDataException();
    }

    public static ArtifactSet Capture(string directory)
    {
        var root = new DirectoryInfo(directory);
        if (!root.Exists || root.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException();

        var result = new ArtifactSet();
        foreach (var item in root.EnumerateFileSystemInfos())
        {
            if (item is not FileInfo file ||
                (file.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
                throw new InvalidDataException();

            result.ValidateName(file.Name);
            using var stream = file.Open(FileMode.Open, FileAccess.Read, FileShare.Read);
            var hash = SHA256.HashData(stream);
            result.entries.Add(file.Name, Convert.ToHexStringLower(hash));
        }
        return result;
    }

    public static ArtifactSet ReadManifest(string path)
    {
        // Manifest names are comparison keys only. Never open paths from the manifest.
        using var file = File.OpenRead(path);
        if (file.Length is 0 or > 1048576) throw new InvalidDataException();
        using var reader = new StreamReader(file, new UTF8Encoding(false, true), false);
        var result = new ArtifactSet();
        while (reader.ReadLine() is { } line)
        {
            if (line.Length < 67 || line[64..66] != "  " || !line[..64].All(char.IsAsciiHexDigit))
                throw new InvalidDataException();
            string name = line[66..];
            result.ValidateName(name);
            result.entries.Add(name, line[..64].ToLowerInvariant());
        }
        if (result.entries.Count == 0) throw new InvalidDataException();
        return result;
    }

    public string Manifest()
    {
        if (entries.Count == 0) throw new InvalidDataException();
        return string.Concat(entries.Select(pair => $"{pair.Value}  {pair.Key}\n"));
    }

    public Verification Compare(ArtifactSet actual)
    {
        var missing = entries.Keys.Except(actual.entries.Keys, StringComparer.Ordinal).ToArray();
        var unexpected = actual.entries.Keys.Except(entries.Keys, StringComparer.Ordinal).ToArray();
        var changed = entries.Where(pair => actual.entries.TryGetValue(pair.Key, out var hash)
            && pair.Value != hash).Select(pair => pair.Key).ToArray();
        return new Verification(actual.entries.Count, missing, unexpected, changed);
    }
}

internal sealed record Verification(int Checked, string[] Missing, string[] Unexpected, string[] Changed)
{
    public bool Passed => Missing.Length == 0 && Unexpected.Length == 0 && Changed.Length == 0;
}
