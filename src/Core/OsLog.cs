using Meitou.Modding;

namespace OutpostServices.Core;

/// <summary>
/// The mod's log: every line goes to Meitou's log.txt as "mod OutpostServices: OS_&lt;EVENT&gt; key=value ...".
/// New mechanics log every step (project rule 5), so the cause of a problem is visible in one read.
/// </summary>
public static class OsLog
{
    static ModContext? _context;

    public static void Bind(ModContext context) => _context = context;

    public static void Info(string evt, string details = "") => Write(false, evt, details);

    public static void Error(string evt, string details = "") => Write(true, evt, details);

    static void Write(bool error, string evt, string details)
    {
        string line = details.Length == 0 ? "OS_" + evt : "OS_" + evt + " " + details;
        if (_context is null)
        {
            Console.WriteLine("mod       OutpostServices: " + line);
            return;
        }

        if (error) _context.LogError(line);
        else _context.Log(line);
    }
}
