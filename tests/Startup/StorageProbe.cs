using Disk = System.IO.File;
using Folders = System.IO.Directory;

namespace GrabbySlappy;

// Count actual store I/O, including failed reads and staging attempts. Fixture setup bypasses these
// nested names. The linked store still parses, guards, migrates and commits its own files.
internal sealed partial class SharedConfigStore {
    internal static int Reads { get; private set; }
    internal static int Writes { get; private set; }

    private static class File {
        internal static byte[] ReadAllBytes(string path) {
            Reads++;
            return Disk.ReadAllBytes(path);
        }
        internal static void Move(string source, string target, bool overwrite = false) {
            Writes++;
            Disk.Move(source, target, overwrite);
        }
        internal static void Replace(string source, string target, string? backup) {
            Writes++;
            Disk.Replace(source, target, backup);
        }
        internal static void Delete(string path) {
            Writes++;
            Disk.Delete(path);
        }
    }

    private static class Directory {
        internal static string[] GetFiles(string path, string pattern) {
            Reads++;
            return Folders.GetFiles(path, pattern);
        }
        internal static void CreateDirectory(string path) {
            Writes++;
            Folders.CreateDirectory(path);
        }
    }
}
