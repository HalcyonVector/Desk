// How far Claude is. Claude Code writes every session to a file on this laptop, and only the kind of each new line,
// the session's name and its folder are looked at. Nothing is changed in Claude's settings.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

enum ClaudeState { Working, Asking, Done, Stopped }

class ClaudeSession
{
    const int FirstLook = 600000, MostAtOnce = 4000000, LongestLine = 300000;

    public string File, Title = "", Folder = "";
    public ClaudeState State = ClaudeState.Stopped;
    public DateTime Written, Since; // Since: when it came to be in this state
    long read = -1;

    // Reads what was added since last time. Gives false when nothing was.
    public bool ReadOn(FileInfo file)
    {
        if (file.Length == read) return false;
        bool first = read < 0;
        using (var stream = new FileStream(File, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            long length = stream.Length, from = first ? length - FirstLook : Math.Max(read, length - MostAtOnce);
            from = Math.Max(0, from);
            bool partial = from > 0 && from != read; // starts in the middle of a line
            stream.Position = from;
            var bytes = new byte[length - from];
            int got = 0, piece;
            while (got < bytes.Length && (piece = stream.Read(bytes, got, bytes.Length - got)) > 0) got += piece;
            int end = Array.LastIndexOf(bytes, (byte)'\n', Math.Max(0, got - 1)) + 1; // the rest is still being written
            read = from + end;
            foreach (string line in Encoding.UTF8.GetString(bytes, 0, end).Split('\n').Skip(partial ? 1 : 0)) Take(line);
        }
        Written = file.LastWriteTime;
        if (first) Since = Written;
        return true;
    }

    void Take(string line)
    {
        bool answer = line.Contains("\"type\":\"assistant\""), given = line.Contains("\"type\":\"user\"");
        if (line.Contains("\"type\":\"custom-title\"")) Title = Text(Parse(line), "customTitle") ?? Title;
        if (!answer && !given) return;
        if (line.Length > LongestLine) // only pictures and long files make lines like this, and Claude goes on after them
        {
            if (given) Now(ClaudeState.Working);
            return;
        }
        var parts = Parse(line);
        string kind = Text(parts, "type");
        if (kind != "assistant" && kind != "user" || IsHelper(parts)) return;
        Folder = Path.GetFileName((Text(parts, "cwd") ?? Folder).TrimEnd('\\', '/'));
        var message = parts.ContainsKey("message") ? parts["message"] as Dictionary<string, object> : null;
        if (message == null || !message.ContainsKey("content")) return;
        if (kind == "assistant") Now(StateAfter(message, parts.ContainsKey("isApiErrorMessage")));
        else TakeWords(message["content"]);
    }

    static bool IsHelper(Dictionary<string, object> parts)
    {
        return parts.ContainsKey("isSidechain") && true.Equals(parts["isSidechain"]);
    }

    static ClaudeState StateAfter(Dictionary<string, object> message, bool failed)
    {
        string reason = Text(message, "stop_reason");
        if (failed) return ClaudeState.Stopped;
        if (reason == null) return ClaudeState.Working;
        if (reason != "tool_use") return ClaudeState.Done;
        bool asks = Pieces(message["content"]).Any(piece => IsQuestion(Text(piece, "name")));
        return asks ? ClaudeState.Asking : ClaudeState.Working;
    }

    static bool IsQuestion(string tool) { return tool == "AskUserQuestion" || tool == "ExitPlanMode"; }

    // What you typed, or what a tool gave back.
    void TakeWords(object content)
    {
        string words = content as string;
        if (words == null) words = Pieces(content).Select(piece => Text(piece, "text")).FirstOrDefault(text => text != null);
        words = words ?? "";
        if (words.StartsWith("<command-") || words.StartsWith("<local-command")) return; // Claude doesn't answer these
        Now(words.StartsWith("[Request interrupted") ? ClaudeState.Stopped : ClaudeState.Working);
    }

    void Now(ClaudeState state)
    {
        if (state != State) Since = DateTime.Now;
        State = state;
    }

    static IEnumerable<Dictionary<string, object>> Pieces(object content)
    {
        var all = content as IEnumerable;
        return all == null || content is string ? new Dictionary<string, object>[0] : all.OfType<Dictionary<string, object>>();
    }

    static string Text(Dictionary<string, object> parts, string name)
    {
        object value;
        return parts != null && parts.TryGetValue(name, out value) ? value as string : null;
    }

    static Dictionary<string, object> Parse(string line)
    {
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        try { return json.DeserializeObject(line) as Dictionary<string, object>; }
        catch (ArgumentException) { return new Dictionary<string, object>(); }
    }
}

class ClaudeWatch
{
    static readonly TimeSpan Recent = TimeSpan.FromHours(24), Given = TimeSpan.FromMinutes(20);
    static readonly string Home = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "projects");

    public List<ClaudeSession> Sessions = new List<ClaudeSession>(); // the latest first
    public Action Changed = delegate { };
    public Action<ClaudeSession> Wants = delegate { }; // it has finished, or asks something
    readonly Dictionary<string, ClaudeSession> known = new Dictionary<string, ClaudeSession>();
    bool looking, started;

    public async void Look()
    {
        if (looking) return;
        looking = true;
        try
        {
            var before = known.ToDictionary(one => one.Key, one => one.Value.State);
            bool any = await Task.Run(() => ReadAll());
            if (!any) return;
            Sessions = known.Values.OrderByDescending(one => one.Written).ToList();
            foreach (var session in started ? Sessions.ToArray() : new ClaudeSession[0])
            {
                ClaudeState was;
                if (!before.TryGetValue(session.File, out was)) was = ClaudeState.Working; // a new session
                bool waits = session.State == ClaudeState.Done || session.State == ClaudeState.Asking;
                if (waits && was != session.State) Wants(session);
            }
            started = true;
            Changed();
        }
        catch (Exception problem) { Program.Log("claude " + problem.Message); }
        finally { looking = false; }
    }

    bool ReadAll()
    {
        if (!Directory.Exists(Home)) return false;
        bool any = false;
        var there = new DirectoryInfo(Home).EnumerateDirectories().SelectMany(folder => folder.EnumerateFiles("*.jsonl"));
        foreach (var file in there.Where(file => DateTime.Now - file.LastWriteTime < Recent))
        {
            ClaudeSession session;
            if (!known.TryGetValue(file.FullName, out session))
            {
                session = new ClaudeSession { File = file.FullName };
                known[file.FullName] = session;
            }
            try { any |= session.ReadOn(file); }
            catch (IOException) { } // it is being written, so the next look gets it
        }
        return any;
    }

    // A session that has written nothing for long was closed halfway.
    public static ClaudeState StateOf(ClaudeSession session)
    {
        bool quiet = session.State == ClaudeState.Working && DateTime.Now - session.Written > Given;
        return quiet ? ClaudeState.Stopped : session.State;
    }
}
