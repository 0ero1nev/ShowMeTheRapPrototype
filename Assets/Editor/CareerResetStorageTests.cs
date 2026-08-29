using System;
using System.IO;
using NUnit.Framework;

public sealed class CareerResetStorageTests
{
    private string root;

    [SetUp]
    public void SetUp()
    {
        root = Path.Combine(Path.GetTempPath(), "rap-career-reset-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    private void Put(string relativePath, string content = "old data")
    {
        var path = Path.Combine(root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, content);
    }

    [Test]
    public void NewGameDeletesCareerLibraryArchivesAndAllSampleSlotsWithoutBackup()
    {
        Put("undergo_career_v1.json");
        Put("undergo_career_v1.json.bak");
        Put("undergo_career_v1.json.tmp");
        Put("music_library/library.json", "invalid JSON must not prevent resetting");
        Put("music_library/beat.wav");
        Put("music_library/vocal.wav");
        Put("music_library/mix.wav");
        Put("music_library/nested/sfx.wav");
        Put("archive_audio/task_00_beat.wav");
        Put("archive_audio/feat_vocal.wav");
        Put("custom_melody_1.sample");
        Put("custom_melody_12.sample");

        Assert.IsTrue(CareerResetStorage.HasData(root));
        CareerResetStorage.Clear(root);

        Assert.IsFalse(CareerResetStorage.HasData(root));
        Assert.IsEmpty(Directory.GetFileSystemEntries(root), "No backup or stale audio may remain.");
    }

    [TestCase("music_library/library.json")]
    [TestCase("music_library/beat.wav")]
    [TestCase("custom_melody_1.sample")]
    [TestCase("custom_melody_42.sample")]
    [TestCase("undergo_career_v1.json.bak")]
    [TestCase("undergo_career_v1.json.tmp")]
    [TestCase("archive_audio/task_00_vocal.wav")]
    public void OrphanedDataIsDetectedAndResetEvenWithoutACareerSave(string file)
    {
        Put(file);
        Assert.IsTrue(CareerResetStorage.HasData(root));
        CareerResetStorage.Clear(root);
        Assert.IsFalse(File.Exists(Path.Combine(root, file)));
        Assert.IsFalse(CareerResetStorage.HasData(root));
    }

    [Test]
    public void ResetDoesNotFollowLibraryPathsOrDeleteSettingsAndExternalOriginals()
    {
        Put("settings.json", "keep settings");
        Put("imports/original.wav", "keep original");
        Put("exports/released.wav", "keep export");
        Put("custom_melody_notes.sample", "not a game sample slot");
        Put("music_library/library.json", "{\"files\":[{\"audioPath\":\"../imports/original.wav\"}]}");
        CareerResetStorage.Clear(root);
        Assert.AreEqual("keep settings", File.ReadAllText(Path.Combine(root, "settings.json")));
        Assert.AreEqual("keep original", File.ReadAllText(Path.Combine(root, "imports/original.wav")));
        Assert.AreEqual("keep export", File.ReadAllText(Path.Combine(root, "exports/released.wav")));
        Assert.IsTrue(File.Exists(Path.Combine(root, "custom_melody_notes.sample")));
        Assert.IsFalse(CareerResetStorage.HasData(root));
    }

    [Test]
    public void ResetIsSafeToRepeatAndDoesNotCreateMissingDataDirectories()
    {
        var missing = Path.Combine(root, "never-started");
        Assert.IsFalse(CareerResetStorage.HasData(missing));
        Assert.DoesNotThrow(() => CareerResetStorage.Clear(missing));
        Assert.DoesNotThrow(() => CareerResetStorage.Clear(missing));
        Assert.IsFalse(Directory.Exists(missing));
        Assert.DoesNotThrow(() => CareerResetStorage.Clear(root));
    }

    [Test]
    public void NewCareerCanSaveWithoutRecoveringOldFiles()
    {
        Put("music_library/old_beat.wav");
        Put("undergo_career_v1.json.bak");
        CareerResetStorage.Clear(root);
        Put("music_library/new_beat.wav", "new beat");
        Put("undergo_career_v1.json", "new career");
        Assert.IsTrue(CareerResetStorage.HasData(root));
        Assert.IsFalse(File.Exists(Path.Combine(root, "music_library/old_beat.wav")));
        Assert.IsFalse(File.Exists(Path.Combine(root, "undergo_career_v1.json.bak")));
        Assert.AreEqual("new beat", File.ReadAllText(Path.Combine(root, "music_library/new_beat.wav")));
    }

    [TestCase("music_library", true)]
    [TestCase("undergo_career_v1.json", false)]
    public void UnexpectedPathTypeFailsExplicitlyBeforeDeletingData(string path, bool isFile)
    {
        Put("undergo_career_v1.json.bak");
        if (isFile) Put(path);
        else Directory.CreateDirectory(Path.Combine(root, path));
        Assert.Throws<IOException>(() => CareerResetStorage.Clear(root));
        Assert.IsTrue(File.Exists(Path.Combine(root, "undergo_career_v1.json.bak")));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase(" ")]
    public void UnspecifiedResetDirectoryIsRejected(string path)
    {
        Assert.Throws<ArgumentException>(() => CareerResetStorage.Clear(path));
    }

    [Test]
    public void FilesystemRootIsNeverAResetTarget()
    {
        Assert.Throws<ArgumentException>(() => CareerResetStorage.Clear(Path.GetPathRoot(root)));
    }
}
