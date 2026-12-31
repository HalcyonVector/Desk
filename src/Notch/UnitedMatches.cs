// Manchester United's matches from ESPN's public scores: what is next, how the last ones went, and the score of one
// being played. Nothing about you is sent. The list is asked for twice a day, and a match every 45 seconds while it is on.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

class UnitedMatch
{
    public string Id, Opponent, League, LeagueCode, Venue, Clock = "";
    public bool Home, Playing, Over;
    public DateTime Start;
    public int Ours, Theirs;

    // W, D or L, or nothing while it isn't over.
    public string Result { get { return !Over ? "" : Ours > Theirs ? "W" : Ours < Theirs ? "L" : "D"; } }
    public string Score { get { return Home ? Ours + "-" + Theirs : Theirs + "-" + Ours; } }
}

class UnitedMatches
{
    const string Service = "https://site.api.espn.com/apis/site/v2/sports/soccer/", Team = "360";
    static readonly TimeSpan ListLasts = TimeSpan.FromHours(12), Retry = TimeSpan.FromMinutes(10);
    static readonly TimeSpan LiveEvery = TimeSpan.FromSeconds(45), Longest = TimeSpan.FromHours(4);
    static readonly TimeSpan Before = TimeSpan.FromMinutes(15);
    static readonly TimeSpan Matchday = TimeSpan.FromHours(12); // late matches there are early in the morning here
    static readonly string OffFile = Path.Combine(Program.Data, "united.txt");

    public Action Changed = delegate { };
    public Action<string, string> Say = delegate { };
    public string Standing = "";
    public bool Tells { get; private set; }
    public bool Failed { get; private set; }
    List<UnitedMatch> all = new List<UnitedMatch>();
    DateTime listAt = DateTime.MinValue, liveAt = DateTime.MinValue;
    string announced = "";
    bool asking;

    public UnitedMatches() { Tells = !File.Exists(OffFile) || File.ReadAllText(OffFile).Trim() != "off"; }

    public bool Any { get { return all.Count > 0; } }
    public UnitedMatch Live { get { return all.Find(match => match.Playing); } }
    public List<UnitedMatch> Coming { get { return all.Where(match => !match.Over && !match.Playing).ToList(); } }
    public List<UnitedMatch> Last(int most)
    {
        return all.Where(match => match.Over).Reverse().Take(most).Reverse().ToList();
    }

    // The match the page dresses up for, from half a day before it until some time after.
    public Dictionary<string, object> ForPage(DateTime now)
    {
        var match = all.Find(one => one.Start - now < Matchday && now - one.Start < Longest);
        if (match == null) return null;
        var start = match.Start.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        return new Dictionary<string, object>
        {
            { "id", match.Id }, { "home", match.Home }, { "opponent", match.Opponent }, { "league", match.League },
            { "venue", match.Venue }, { "start", (long)start.TotalMilliseconds }, { "playing", match.Playing },
            { "over", match.Over }, { "clock", match.Clock }, { "ours", match.Ours }, { "theirs", match.Theirs },
        };
    }

    public void SwitchTelling()
    {
        Tells = !Tells;
        File.WriteAllText(OffFile, Tells ? "on" : "off");
        Changed();
    }

    // Called every few seconds. It asks the service only when there is something to ask.
    public async void Look()
    {
        if (asking) return;
        var now = DateTime.Now;
        var match = all.Find(one => !one.Over && one.Start - now < TimeSpan.FromMinutes(1) && now - one.Start < Longest);
        TellKickOff(now);
        if (match != null && now - liveAt < LiveEvery) return;
        if (match == null && now - listAt < (Failed ? Retry : ListLasts)) return;
        asking = true;
        try
        {
            if (match != null) await FollowMatch(match);
            else await ReadList();
            Failed = false;
        }
        catch (Exception problem)
        {
            Failed = true;
            Program.Log("matches " + problem.GetType().Name + " " + problem.Message);
        }
        finally
        {
            if (match != null) liveAt = DateTime.Now;
            else listAt = DateTime.Now;
            asking = false;
        }
        Changed();
    }

    async Task ReadList()
    {
        string team = Service + "all/teams/" + Team;
        var read = await Task.Run(delegate
        {
            var matches = Events(Ask(team + "/schedule")).Concat(Events(Ask(team + "/schedule?fixture=true")));
            return Tuple.Create(Arrange(matches), StandingIn(Ask(team)));
        });
        all = read.Item1;
        Standing = read.Item2;
    }

    async Task FollowMatch(UnitedMatch match)
    {
        string address = Service + match.LeagueCode + "/scoreboard/" + match.Id;
        var now = await Task.Run(() => ReadMatch(Ask(address)));
        if (now == null) return;
        TellNews(match, now);
        // This answer leaves out the league, which the list already gave.
        now.League = match.League;
        now.LeagueCode = match.LeagueCode;
        all[all.IndexOf(match)] = now;
        if (now.Over) listAt = DateTime.MinValue; // the table has changed too
    }

    void TellKickOff(DateTime now)
    {
        var next = Coming.FirstOrDefault();
        if (!Tells || next == null || announced == next.Id) return;
        var left = next.Start - now;
        if (left > Before || left < TimeSpan.Zero) return;
        announced = next.Id;
        Say("Kick-off in " + Math.Ceiling(left.TotalMinutes) + " min", Title(next));
    }

    void TellNews(UnitedMatch before, UnitedMatch now)
    {
        string news = News(before, now);
        if (Tells && news.Length > 0) Say(news, Title(now) + ", " + now.Score + (now.Over ? "" : ", " + now.Clock));
    }

    // Desk can start in the middle of a match, and goals from before that are not news.
    public static string News(UnitedMatch before, UnitedMatch now)
    {
        if (now.Over) return now.Result == "W" ? "United win" : now.Result == "D" ? "It ends in a draw" : "Full time";
        if (!before.Playing) return "";
        if (now.Ours > before.Ours) return "Goal for United!";
        if (now.Theirs > before.Theirs) return "Goal for " + now.Opponent;
        return now.Ours < before.Ours || now.Theirs < before.Theirs ? "A goal was taken back" : "";
    }

    public static string Title(UnitedMatch match)
    {
        return match.Home ? "Man United v " + match.Opponent : match.Opponent + " v Man United";
    }

    /* ---------- reading the answers ---------- */

    static Dictionary<string, object> Ask(string address)
    {
        var answer = Outside.Get(address);
        if (answer.Code != 200) throw new InvalidDataException("answer " + answer.Code);
        return Parse(Encoding.UTF8.GetString(answer.Body));
    }

    public static Dictionary<string, object> Parse(string text)
    {
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        return (Dictionary<string, object>)json.DeserializeObject(text);
    }

    public static IEnumerable<UnitedMatch> Events(Dictionary<string, object> answer)
    {
        return Many(answer, "events").Select(ReadMatch).Where(match => match != null).ToList();
    }

    // The two lists can share a match while it is being played.
    public static List<UnitedMatch> Arrange(IEnumerable<UnitedMatch> matches)
    {
        return matches.GroupBy(match => match.Id).Select(same => same.First()).OrderBy(match => match.Start).ToList();
    }

    public static UnitedMatch ReadMatch(Dictionary<string, object> its)
    {
        var game = Many(its, "competitions").FirstOrDefault();
        if (game == null) return null;
        var sides = Many(game, "competitors").ToList();
        var ours = sides.Find(side => Text(One(side, "team"), "id") == Team);
        var theirs = sides.Find(side => Text(One(side, "team"), "id") != Team);
        if (ours == null || theirs == null) return null;
        var status = One(game, "status");
        var type = One(status, "type");
        string state = Text(type, "state"), name = Text(One(theirs, "team"), "shortDisplayName");
        var league = One(its, "league");
        return new UnitedMatch
        {
            Id = Text(its, "id"),
            Opponent = name.Length > 0 ? name : Text(One(theirs, "team"), "displayName"),
            Home = Text(ours, "homeAway") == "home",
            Start = DateTime.Parse(Text(its, "date"), CultureInfo.InvariantCulture),
            League = Text(league, "abbreviation"),
            LeagueCode = Text(league, "slug"),
            Venue = Text(One(game, "venue"), "fullName"),
            Playing = state == "in",
            // A match that is put off counts as over too, but has no result.
            Over = state == "post" && Text(type, "completed") == "True",
            Clock = Text(type, "shortDetail"),
            Ours = Goals(ours),
            Theirs = Goals(theirs),
        };
    }

    public static string StandingIn(Dictionary<string, object> answer)
    {
        return Text(One(answer, "team"), "standingSummary").Replace("English Premier League", "the Premier League");
    }

    // The score is a number of its own in one answer, and wrapped with other facts in another.
    static int Goals(Dictionary<string, object> side)
    {
        var wrapped = One(side, "score");
        string goals = wrapped.Count > 0 ? Text(wrapped, "displayValue") : Text(side, "score");
        int number;
        return int.TryParse(goals, out number) ? number : 0;
    }

    static string Text(Dictionary<string, object> its, string name)
    {
        object value;
        return its.TryGetValue(name, out value) && value != null ? Convert.ToString(value, CultureInfo.InvariantCulture) : "";
    }

    static Dictionary<string, object> One(Dictionary<string, object> its, string name)
    {
        object value;
        its.TryGetValue(name, out value);
        return value as Dictionary<string, object> ?? new Dictionary<string, object>();
    }

    static IEnumerable<Dictionary<string, object>> Many(Dictionary<string, object> its, string name)
    {
        object value;
        its.TryGetValue(name, out value);
        return (value as IEnumerable ?? new object[0]).OfType<Dictionary<string, object>>();
    }
}
