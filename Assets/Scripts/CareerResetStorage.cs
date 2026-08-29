using System;
using System.Collections.Generic;
using System.IO;

// Only game-owned career data is reset. Never follow audioPath entries in
// library.json: imported originals and exported files may live elsewhere.
public static class CareerResetStorage
{
    public const string CareerFileName = "undergo_career_v1.json";
    public const string ArchiveDirectoryName = "archive_audio";
    public const string LibraryDirectoryName = "music_library";

    public static bool HasData(string persistentDirectory)
    {
        var root = ValidateRoot(persistentDirectory);
        foreach (var directory in DataDirectories(root))
            if (Directory.Exists(directory) || File.Exists(directory)) return true;
        foreach (var file in DataFiles(root))
            if (File.Exists(file) || Directory.Exists(file)) return true;
        return false;
    }

    // Exceptions propagate so the title screen cannot report a fresh start
    // when a locked/inaccessible file was actually left behind.
    public static void Clear(string persistentDirectory)
    {
        var root = ValidateRoot(persistentDirectory);
        var files = DataFiles(root);
        var directories = DataDirectories(root);
        foreach (var directory in directories)
            if (File.Exists(directory))
                throw new IOException("Expected a career data directory: " + directory);
        foreach (var file in files)
            if (Directory.Exists(file))
                throw new IOException("Expected a career data file: " + file);

        foreach (var directory in directories)
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        foreach (var file in files)
            if (File.Exists(file)) File.Delete(file);
    }

    private static string[] DataDirectories(string root) => new[]
    {
        Path.Combine(root, LibraryDirectoryName),
        Path.Combine(root, ArchiveDirectoryName)
    };

    private static List<string> DataFiles(string root)
    {
        var save = Path.Combine(root, CareerFileName);
        var files = new List<string> { save, save + ".bak", save + ".tmp" };
        if (!Directory.Exists(root)) return files;
        const string prefix = "custom_melody_";
        const string extension = ".sample";
        // Include obsolete slot numbers as well as the slots in this build.
        foreach (var path in Directory.GetFiles(root, prefix + "*" + extension,
                     SearchOption.TopDirectoryOnly))
        {
            var name = Path.GetFileName(path);
            var slot = name.Substring(prefix.Length,
                name.Length - prefix.Length - extension.Length);
            if (slot.Length > 0 && Array.TrueForAll(slot.ToCharArray(),
                    character => character >= '0' && character <= '9'))
                files.Add(path);
        }
        return files;
    }

    private static string ValidateRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("A game data directory is required.", nameof(path));
        var fullPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar);
        if (fullPath.Length == 0 || fullPath == Path.GetPathRoot(fullPath)?.TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            throw new ArgumentException("Cannot reset a filesystem root.", nameof(path));
        return fullPath;
    }
}
