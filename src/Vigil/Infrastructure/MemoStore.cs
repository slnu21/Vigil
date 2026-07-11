using System;
using System.IO;
using System.Text;

namespace Vigil.Infrastructure;

/// <summary>
/// Persists the flyout's quick-memo text as a plain UTF-8 file under %APPDATA%\Vigil\memo.txt.
/// Loads are lock-tolerant; saves are atomic (temp + move) and best-effort (never throw).
/// </summary>
public sealed class MemoStore
{
    private static readonly string Dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vigil");

    private static readonly string FilePath = Path.Combine(Dir, "memo.txt");

    public string Load()
    {
        try
        {
            return File.Exists(FilePath) ? File.ReadAllText(FilePath, Encoding.UTF8) : "";
        }
        catch
        {
            return "";
        }
    }

    public void Save(string text)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, text ?? "", new UTF8Encoding(false));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch
        {
            // Non-fatal: memo persistence is best-effort.
        }
    }
}
