using System.Text.RegularExpressions;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Harness;

/// <summary>
/// The Midnight Open's finish bonus (JAK-156, docs/dev/WEEKEND-OPEN-PAY-SPEC-2026-12-24.md section 2.2): the data and its knobs, every
/// placement played out against its conceded and left twins, the forfeit flag and its save line, the loaner, the two pay sites
/// (never both), the Brawl and the Invitational paying none, and the source scans that hold the app to passing the duel's end.
/// </summary>
public static partial class AlleyTest
{
    /// <summary>
    /// The Open's table (WEEKEND-OPEN-PAY-SPEC section 2.3, from AlleyEconomy's knobs): net DP an entry by placement (champion ... round
    /// of 16), played out (placement + finish - entry) and with a conceded or left game (placement - entry). The shipped values are pinned
    /// once, by <see cref="OpenFinishChecks"/>' knob check.
    /// </summary>
    public static int[] OpenPlayedNet => AlleyEconomy.OpenPay.Select(x => x + AlleyEconomy.OpenFinish - AlleyEconomy.OpenEntry).ToArray();
    public static int[] OpenConcededNet => AlleyEconomy.OpenPay.Select(x => x - AlleyEconomy.OpenEntry).ToArray();

    /// <summary>How a test bracket's games end: all played; the losing games conceded; the losing games left (SettleAbandoned); a title with the final's game 1 conceded.</summary>
    public enum OpenWay { Played, Conceded, Left, TitleConcededGame, TitleLeftGame }

    /// <summary>
    /// One alley bracket through the engine: you win until the round you lose in (-1: never; the Bo3 final lost 0-2), each game
    /// ended as <paramref name="way"/> says. Returns the save, the bracket, your results, the finish and the net DP.
    /// </summary>
    public static (Profile p, Bracket b, List<BracketResult> results, BracketReward? end, int net) PlayOpen(Setup s, Deck starter, ICardDataProvider cards,
        PrintingIndex printings, Library library, string kind, int loseIn, OpenWay way, uint salt, bool loaner = false)
    {
        var q = OrvelOpen(starter, cards, printings, library, salt);
        int dp0 = q.Dp;
        var b = Brackets.EnterAlley(q, s.Data, kind, s.Ctx, "fire-king-snake-eye")!;
        var results = new List<BracketResult>();
        for (int guard = 0; b.YourMatch() >= 0 && guard < 20; guard++)
        {
            int m = b.YourMatch();
            bool final = m == b.Final, lose = b.RoundOf(m) == loseIn;
            int game = final ? b.FinalGamesA + b.FinalGamesB : 0;
            int winner = lose ? 1 : 0;
            var end = DuelEnd.Natural;
            if (lose && way == OpenWay.Conceded) end = DuelEnd.Conceded;
            if (final && game == 0 && way is OpenWay.TitleConcededGame or OpenWay.TitleLeftGame)
            {
                winner = 1;
                end = way == OpenWay.TitleConcededGame ? DuelEnd.Conceded : DuelEnd.Left;
            }
            Brackets.StartYours(b);
            bool leave = (lose && way == OpenWay.Left) || end == DuelEnd.Left;
            var r = leave ? Brackets.SettleAbandoned(q, library) : Brackets.RecordYours(q, library, b, winner, loaner && results.Count == 0, null, end);
            if (r == null) break;
            results.Add(r);
        }
        Brackets.SkipToEnd(b);
        var fin = Brackets.Finish(q, library, b, null, s.Packs);
        return (q, b, results, fin, q.Dp - dp0);
    }

    private static void OpenFinishChecks(Setup s, Deck starter, ICardDataProvider cards, PrintingIndex printings, Library library, string root, Action<string, bool> Check)
    {
        var data = s.Data;
        var ctx = s.Ctx;
        Console.WriteLine("  The Midnight Open's finish bonus (JAK-156):");
        int finish = AlleyEconomy.OpenFinish;
        var openSpec = data.Brackets.FirstOrDefault(x => x.Kind == Brackets.MidnightKind);
        var brawlSpec = data.Brackets.FirstOrDefault(x => x.Kind == Brackets.BrawlKind);
        var invSpec = data.Brackets.FirstOrDefault(x => x.Kind == Brackets.InvitationalKind);

        // ---- The numbers: AlleyEconomy and alley-events.txt say the same ----
        // The one place the shipped table is pinned (spec 2.3): pay, finish, entry and the nets they make.
        Check($"the Open's numbers: AlleyEconomy pays {string.Join("/", AlleyEconomy.OpenPay)} and a finish of {finish:N0} (nets played {string.Join(" / ", OpenPlayedNet.Select(x => x.ToString("+#,0;-#,0")))}, "
              + $"conceded {string.Join(" / ", OpenConcededNet.Select(x => x.ToString("+#,0;-#,0")))}); alley-events.txt's `finish:` reads "
              + $"{openSpec?.Finish} for the Open, {brawlSpec?.Finish} for the Brawl, {invSpec?.Finish} for the Invitational (no `finish:` line: 0); FinishFor agrees",
            AlleyEconomy.OpenPay.SequenceEqual(new[] { 3050, 1350, 700, 300, 0 }) && finish == 2400 && AlleyEconomy.OpenEntry == 2500
            && OpenPlayedNet.SequenceEqual(new[] { 2950, 1250, 600, 200, -100 }) && OpenConcededNet.SequenceEqual(new[] { 550, -1150, -1800, -2200, -2500 })
            && openSpec != null && openSpec.Finish == finish && openSpec.Pay.SequenceEqual(AlleyEconomy.OpenPay)
            && brawlSpec != null && brawlSpec.Finish == 0 && invSpec != null && invSpec.Finish == 0
            && Brackets.FinishFor(Brackets.MidnightKind) == finish && Brackets.FinishFor(Brackets.BrawlKind) == 0 && Brackets.FinishFor(Brackets.InvitationalKind) == 0
            && Brackets.FinishFor(Brackets.LocalsKind) == 0 && AlleyEconomy.BrawlFinish == 0 && AlleyEconomy.InvitationalFinish == 0);

        // ---- The data's refusals: a finish that differs from the knob, and the rules a paying bracket keeps ----
        {
            string openPay = "pay: " + string.Join(" ", AlleyEconomy.OpenPay), openFinish = $"finish: {finish}";
            List<string> Bad(string text) => AlleyData.Parse(text, cards).Problems(ctx).Where(x => x.StartsWith("Midnight Open:") || x.StartsWith("Alley Brawl:")).ToList();
            bool shipped = s.EventsText.Contains(openPay) && s.EventsText.Contains(openFinish);
            var off = Bad(Regex.Replace(s.EventsText, Regex.Escape(openFinish) + @"[^\n]*", $"finish: {finish - 100}"));
            var gone = Bad(Regex.Replace(s.EventsText, Regex.Escape(openFinish) + @"[^\n]*\n", ""));
            var brawl = Bad(s.EventsText.Replace("pay: 900 650 400 150", "pay: 900 650 400 150\nfinish: 500"));
            // Knobs swapped with the data (so the equality holds), each breaking one of the paying bracket's rules.
            var knob = AlleyEconomy.OpenPay;
            List<string> Swapped(int[] pay)
            {
                AlleyEconomy.OpenPay = pay;
                try { return Bad(Regex.Replace(s.EventsText, Regex.Escape(openPay), "pay: " + string.Join(" ", pay))); }
                finally { AlleyEconomy.OpenPay = knob; }
            }
            int[] With(int k, int v) { var x = knob.ToArray(); x[k] = v; return x; }
            int exitBack = AlleyEconomy.OpenEntry;                                        // a played last place paying the entry back
            var exitPays = Swapped(With(knob.Length - 1, exitBack - finish));
            var rising = Swapped(With(2, knob[1] + 50));                                  // a semi above a finalist
            int richTitle = AlleyData.FinishDuelCap * 5 + AlleyEconomy.OpenEntry - finish + 50; // a title netting past the cap over 5 duels
            var rich = Swapped(With(0, richTitle));
            var clean = Bad(s.EventsText);
            Check($"alley-events.txt's `finish:` is checked against AlleyEconomy: the shipped data has no Open or Brawl problem ({clean.Count}); finish 2300 "
                  + $"(\"{off.FirstOrDefault()}\"), no finish line (\"{gone.FirstOrDefault(x => x.Contains("finish"))}\") and a Brawl `finish: 500` (\"{brawl.FirstOrDefault()}\") are refused; with the knobs moved "
                  + $"too, a played round-of-16 exit at the entry (\"{exitPays.FirstOrDefault()}\"), a semi paying above a finalist (\"{rising.FirstOrDefault()}\") and a title over "
                  + $"{AlleyData.FinishDuelCap:N0} a duel (\"{rich.FirstOrDefault()}\") are refused",
                shipped && clean.Count == 0
                && off.Count == 1 && off[0].Contains($"finish {finish - 100:N0} differs from AlleyEconomy's {finish:N0}")
                && gone.Any(x => x.Contains($"finish 0 differs from AlleyEconomy's {finish:N0}"))
                && brawl.Count == 1 && brawl[0].StartsWith("Alley Brawl: finish 500 differs")
                && exitPays.Count == 1 && exitPays[0].Contains($"the last place played out pays {exitBack:N0} DP back, not below the {AlleyEconomy.OpenEntry:N0} entry")
                && rising.Count == 1 && rising[0].Contains($"placement 2 pays {knob[1] + 50:N0}, more than placement 1's {knob[1]:N0}")
                && rich.Count == 1 && rich[0].Contains($"a title nets {richTitle + finish - AlleyEconomy.OpenEntry:N0} DP in 5 duels"));
        }

        // ---- Every placement played out pays the table; each twin with a conceded or a left knockout pays its placement only ----
        var rows = new List<string>();
        bool playedOk = true, concededOk = true, leftOk = true;
        for (int place = 0; place <= 4; place++)
        {
            int loseIn = place == 0 ? -1 : 4 - place;
            uint salt = 0xF1A1500u + (uint)place * 16;
            var played = PlayOpen(s, starter, cards, printings, library, Brackets.MidnightKind, loseIn, OpenWay.Played, salt);
            var conceded = PlayOpen(s, starter, cards, printings, library, Brackets.MidnightKind, loseIn, place == 0 ? OpenWay.TitleConcededGame : OpenWay.Conceded, salt);
            var left = PlayOpen(s, starter, cards, printings, library, Brackets.MidnightKind, loseIn, place == 0 ? OpenWay.TitleLeftGame : OpenWay.Left, salt + 1);
            var knock = played.results.LastOrDefault(r => r.Out);
            int earned = played.p.DpEarned.GetValueOrDefault(Ledger.AlleyFinish);
            // Played out: the bonus once, at the knockout (RecordYours) or the title (Finish), never both.
            bool p1 = played.end != null && played.b.Placement() == place && played.net == OpenPlayedNet[place] && earned == finish && !played.b.Forfeited
                      && (place == 0
                          ? knock == null && played.end.Finish == finish && !played.end.FinishLost && played.end.Summary.Contains(Brackets.FinishText(finish))
                          : knock != null && knock.Finish == finish && !knock.FinishLost && played.end.Finish == 0 && !played.end.FinishLost && knock.Reward.Summary.Contains(Brackets.FinishText(finish)))
                      && played.p.DpEarned.GetValueOrDefault(Ledger.Alley) == AlleyEconomy.OpenPay[place] && Ledger.Net(played.p) == played.p.Dp - Profile.StartingDp
                      && played.results.All(r => r.Reward.Exp > 0 && !r.Reward.Conceded);
            bool Twin((Profile p, Bracket b, List<BracketResult> results, BracketReward? end, int net) t) =>
                t.end != null && t.b.Placement() == place && t.net == OpenConcededNet[place] && t.b.Forfeited && !t.p.DpEarned.ContainsKey(Ledger.AlleyFinish)
                && t.p.DpEarned.GetValueOrDefault(Ledger.Alley) == AlleyEconomy.OpenPay[place]
                && (place == 0 ? t.end.FinishLost && t.end.Finish == 0 && t.end.Summary.Contains(Brackets.FinishLostText)
                    : t.results.Last(r => r.Out) is var k && k.FinishLost && k.Finish == 0 && k.Reward.Summary.Contains(Brackets.FinishLostText) && t.end.Finish == 0 && !t.end.FinishLost)
                // A conceded or left game is a loss that earns no EXP; every played one earns it.
                && t.results.All(r => (r.Reward.Conceded ? r.Reward.Exp == 0 && r.Reward.LevelUps.Count == 0 : r.Reward.Exp > 0)) && t.results.Count(r => r.Reward.Conceded) >= 1;
            bool c1 = Twin(conceded), l1 = Twin(left);
            playedOk &= p1;
            concededOk &= c1;
            leftOk &= l1;
            rows.Add($"{Brackets.PlacementText(place).ToLowerInvariant()} {played.net:+#,0;-#,0} / {conceded.net:+#,0;-#,0} / {left.net:+#,0;-#,0}{(p1 && c1 && l1 ? "" : " (FAIL)")}");
        }
        Check($"the Open played out nets the table at every placement, the bonus ({finish:N0} under {Ledger.AlleyFinish}) once at the knockout or the title "
              + "(played / a conceded knockout, or the title with the final's game 1 conceded / the same left mid-duel): " + string.Join("; ", rows), playedOk);
        Check($"a conceded game loses the whole bonus and keeps the placement its wins earned ({string.Join(" / ", OpenConcededNet.Select(x => x.ToString("+#,0;-#,0")))}), earning no EXP, "
              + $"the result saying \"{Brackets.FinishLostText}\"", concededOk);
        Check("a game left mid-duel (SettleAbandoned, a Left end) loses it the same way", leftOk);

        // ---- A won game conceded (the other side never concedes, but a decided win not played out is a forfeit too) and a draw ----
        {
            var q = OrvelOpen(starter, cards, printings, library, 0xF1A1600);
            var b = Brackets.EnterAlley(q, data, Brackets.MidnightKind, ctx, "fire-king-snake-eye")!;
            Brackets.StartYours(b);
            var drawn = Brackets.RecordYours(q, library, b, 2, false, null, DuelEnd.Conceded)!;
            bool afterDraw = b.Forfeited;
            Brackets.StartYours(b);
            var won = Brackets.RecordYours(q, library, b, 0, false, null, DuelEnd.Conceded)!;
            Check($"a draw changes nothing, Forfeited included ({afterDraw}); a won game whose end didn't count sets it ({b.Forfeited}; a win keeps its EXP: {won.Reward.Exp})",
                drawn.Replay && !afterDraw && b.Forfeited && !won.Reward.Conceded && won.Reward.Exp > 0);
        }

        // ---- A Left end is always a loss, whatever winner the caller passes: out, forfeited, no bonus ----
        {
            var q = OrvelOpen(starter, cards, printings, library, 0xF1A1650);
            int dp0 = q.Dp;
            var b = Brackets.EnterAlley(q, data, Brackets.MidnightKind, ctx, "fire-king-snake-eye")!;
            Brackets.StartYours(b);
            var r = Brackets.RecordYours(q, library, b, 0, false, null, DuelEnd.Left)!;
            Brackets.SkipToEnd(b);
            var fin = Brackets.Finish(q, library, b, null, s.Packs);
            Check($"RecordYours with winner 0 and a Left end records a loss (\"{r.Reward.Summary}\"): out in the round of 16, forfeited, no finish bonus, no EXP "
                  + $"({q.Dp - dp0:+#,0;-#,0} DP, the conceded round of 16's {OpenConcededNet[4]:+#,0;-#,0})",
                r.Out && r.Placement == 4 && b.YouOut && b.Forfeited && r.FinishLost && r.Finish == 0 && r.Reward.Conceded && r.Reward.Exp == 0
                && fin != null && !q.DpEarned.ContainsKey(Ledger.AlleyFinish) && q.Dp - dp0 == OpenConcededNet[4]);
        }

        // ---- A loaner (the alley refuses them; the engine's rule holds anyway): no bonus ----
        {
            var t = PlayOpen(s, starter, cards, printings, library, Brackets.MidnightKind, 0, OpenWay.Played, 0xF1A1700, loaner: true);
            var k = t.results.LastOrDefault(r => r.Out);
            Check($"a loaner played: no finish bonus, its own reason ({k?.Reward.Summary})", t.b.Loaned && k != null && k.FinishLost && k.Finish == 0 && !t.p.DpEarned.ContainsKey(Ledger.AlleyFinish)
                && k.Reward.Summary.Contains(Brackets.FinishLoanedText) && !k.Reward.Summary.Contains(Brackets.FinishLostText));
        }

        // ---- The Brawl and the Invitational: no finish, played out or not ----
        {
            var brawlTries = new List<(int net, bool any)>();
            for (int loseIn = -1; loseIn < 3; loseIn++)
            {
                var t = PlayOpen(s, starter, cards, printings, library, Brackets.BrawlKind, loseIn, OpenWay.Played, 0xF1A1800 + (uint)(loseIn + 1));
                bool any = t.p.DpEarned.ContainsKey(Ledger.AlleyFinish) || t.results.Any(r => r.Finish != 0 || r.FinishLost) || (t.end?.Finish ?? 0) != 0 || (t.end?.FinishLost ?? false)
                           || t.results.Any(r => r.Reward.Summary.Contains("inish bonus")) || (t.end?.Summary.Contains("inish bonus") ?? false);
                brawlTries.Add((t.net, any));
            }
            var inv = ReadyInvitational(s, cards);
            var invPacks = ContrabandPacks.NoLimits(inv.Data, inv.Ctx);
            var ip = OrvelOpen(starter, cards, printings, library, 0xF1A1810);
            ClearNoLimits(ip);
            int ip0 = ip.Dp;
            if (Brackets.EnterBlocked(ip, inv.Data, Brackets.InvitationalKind) == null) PlayInvitational(ip, inv, library, s.Packs, invPacks, -1);
            Check($"the Alley Brawl played out pays no finish bonus and stays below its entry at every placement ({string.Join(", ", brawlTries.Select(x => $"{x.net:+#,0;-#,0}"))}); "
                  + $"the Invitational's title neither ({ip.Dp - ip0:+#,0;-#,0})",
                brawlTries.All(x => !x.any && x.net < 0) && brawlTries.Count == 4 && ip.AlleyBrackets.GetValueOrDefault(Brackets.InvitationalKind)?.Titles == 1
                && !ip.DpEarned.ContainsKey(Ledger.AlleyFinish) && ip.Dp - ip0 < 0);
        }

        // ---- The save line: "bracketforfeit 1" right after "bracket", only when forfeited; an old save without it counts as played (M5) ----
        {
            var q = OrvelOpen(starter, cards, printings, library, 0xF1A1900);
            var b = Brackets.EnterAlley(q, data, Brackets.MidnightKind, ctx, "fire-king-snake-eye")!;
            Brackets.StartYours(b);
            Brackets.RecordYours(q, library, b, 0, false);
            var cleanText = SaveText(q);
            // Game 2 (the quarter-final) won by a concession that didn't count: forfeited.
            Brackets.StartYours(b);
            Brackets.RecordYours(q, library, b, 0, false, null, DuelEnd.Conceded);
            var text = SaveText(q);
            var lines = text.Split('\n');
            int at = Array.FindIndex(lines, l => l.StartsWith("bracket ", StringComparison.Ordinal));
            var back = FromText(text, printings, cards);
            var backText = SaveText(back);
            var rtDiff = string.Join(" | ", text.Split('\n').Except(backText.Split('\n')).Concat(backText.Split('\n').Except(text.Split('\n')).Select(l => "back: " + l)).Take(4));
            // The same save written before this update: no bracketforfeit line. Loaded, it finishes under the new table with its bonus.
            var oldText = string.Join("\n", lines.Where(l => !l.StartsWith("bracketforfeit", StringComparison.Ordinal)));
            var old = FromText(oldText, printings, cards);
            int oldDp = old.Dp;
            var ob = old.Bracket!;
            while (ob.YourMatch() >= 0) { Brackets.StartYours(ob); Brackets.RecordYours(old, library, ob, 0, false); }
            Brackets.SkipToEnd(ob);
            var oldEnd = Brackets.Finish(old, library, ob, null, s.Packs)!;
            var zero = FromText(text.Replace("bracketforfeit 1", "bracketforfeit 0"), printings, cards);
            Check($"the save: \"bracketforfeit 1\" only once forfeited ({cleanText.Contains("bracketforfeit")} before), right after the bracket line (line {at + 1}: \"{(at + 1 < lines.Length ? lines[at + 1] : "")}\"), "
                  + $"round-trips byte for byte ({(backText == text ? "yes" : rtDiff)}); a save without it (an Open under way at the update) loads unforfeited and its title pays {oldEnd.Finish:N0} "
                  + $"({old.Dp - oldDp:+#,0;-#,0} DP for the rest); \"bracketforfeit 0\" reads unforfeited",
                !cleanText.Contains("bracketforfeit") && at >= 0 && lines[at + 1] == "bracketforfeit 1" && lines.Count(l => l.StartsWith("bracketforfeit", StringComparison.Ordinal)) == 1
                && back.Bracket != null && back.Bracket.Forfeited && backText == text
                && !ob.Forfeited && oldEnd.Placement == 0 && oldEnd.Finish == finish && old.DpEarned.GetValueOrDefault(Ledger.AlleyFinish) == finish
                && old.Dp - oldDp == AlleyEconomy.OpenPay[0] + finish && zero.Bracket != null && !zero.Bracket.Forfeited
                && CardRenumbers.KeysWithoutIds.Contains("bracketforfeit"));
        }

        // ---- Never twice: a done bracket pays its knockout's bonus once; a finished one isn't recorded again ----
        {
            var t = PlayOpen(s, starter, cards, printings, library, Brackets.MidnightKind, 2, OpenWay.Played, 0xF1A1A00);
            var again = Brackets.RecordYours(t.p, library, t.b, 1, false);
            Check($"a knockout pays the bonus at the knockout only: Finish adds none ({t.end?.Finish}), the done bracket records nothing more ({again == null}); "
                  + $"alley.finish {t.p.DpEarned.GetValueOrDefault(Ledger.AlleyFinish):N0} in all",
                t.end != null && t.end.Finish == 0 && again == null && t.p.DpEarned.GetValueOrDefault(Ledger.AlleyFinish) == finish);
        }

        // ---- Source scans: the two pay sites, the ends passed (a test that fails without the code) ----
        {
            string Read(params string[] parts) { var f = Path.Combine(new[] { root }.Concat(parts).ToArray()); return File.Exists(f) ? File.ReadAllText(f) : ""; }
            var brackets = Read("src", "Ygo.Engine", "Campaign", "Brackets.cs");
            var live = Read("src", "Ygo.Engine", "Campaign", "LiveDuels.cs");
            var app = Read("unity", "Assets", "Scripts", "DuelController.Brackets.cs");
            string Body(string text, string head)
            {
                int i = text.IndexOf(head, StringComparison.Ordinal);
                if (i < 0) return "";
                int open = text.IndexOf('{', i), depth = 0;
                for (int j = open; j >= 0 && j < text.Length; j++)
                {
                    if (text[j] == '{') depth++;
                    else if (text[j] == '}' && --depth == 0) return text.Substring(open, j - open + 1);
                }
                return "";
            }
            var settle = Body(brackets, "public static BracketResult? SettleAbandoned(");
            bool settleLeft = Regex.IsMatch(settle, @"RecordYours\([^;]*DuelEnd\.Left[^;]*\);");
            bool localsLeft = Regex.IsMatch(live, @"Brackets\.RecordYours\([^;]*live\.Loaner[^;]*DuelEnd\.Left[^;]*\);");
            // The app's result: the RecordYours call in FinishBracketDuel passes the duel's end.
            var finishDuel = Body(app, "private bool FinishBracketDuel(");
            // The end must come from the duel: never a DuelEnd literal; either EndOf(...) itself or a variable assigned from it in the method.
            static bool FromDuel(string body, out string arg)
            {
                var m = Regex.Match(body, @"Brackets\.RecordYours\([^;]*\bend:\s*([^,;)]+(?:\([^)]*\))?)[^;]*\);");
                arg = m.Success ? m.Groups[1].Value.Trim() : "";
                return arg.Length > 0 && !arg.Contains("DuelEnd.")
                       && (arg.Contains("EndOf(") || (Regex.IsMatch(arg, @"^\w+$") && Regex.IsMatch(body, @"\b" + Regex.Escape(arg) + @"\s*=\s*[^;=]*\bEndOf\(")));
            }
            bool appEnd = FromDuel(finishDuel, out var appArg);
            // The scan's own refusals, on the method's text with the end swapped for a literal, a literal-held variable, or dropped.
            const string fake = "var end = CareerDuelContext.EndOf(reason);\n var r = Brackets.RecordYours(_profile, _library, b, w, loaner, _campaign.Matchups, end: end);";
            bool scanRefuses = FromDuel(fake, out _)
                               && !FromDuel(fake.Replace("end: end", "end: DuelEnd.Natural"), out _)
                               && !FromDuel(fake.Replace("end: end", "end: DuelEnd.Left"), out _)
                               && !FromDuel(fake.Replace("CareerDuelContext.EndOf(reason)", "DuelEnd.Natural"), out _)
                               && !FromDuel(fake.Replace(", end: end", ""), out _);
            // Only Brackets.PayFinish earns alley.finish (in the engine and the app), and it's called at the two sites: RecordYours and Finish.
            var earners = new List<string>();
            foreach (var dir in new[] { Path.Combine(root, "src", "Ygo.Engine"), Path.Combine(root, "unity", "Assets", "Scripts") })
                if (Directory.Exists(dir))
                    foreach (var f in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
                    {
                        var text = File.ReadAllText(f);
                        foreach (Match mm in Regex.Matches(text, @"Earn\(\s*(Ledger\.AlleyFinish|""alley\.finish"")"))
                            earners.Add($"{Path.GetFileName(f)}:{text.Substring(0, mm.Index).Count(ch => ch == '\n') + 1}");
                    }
            var payFinish = Body(brackets, "private static string? PayFinish(");
            int calls = Regex.Matches(brackets, @"\bPayFinish\(profile, b,").Count;
            bool inRecord = Body(brackets, "public static BracketResult? RecordYours(").Contains("PayFinish(profile, b,");
            bool inFinish = Body(brackets, "public static BracketReward? Finish(").Contains("PayFinish(profile, b,");
            Check($"source scans: SettleAbandoned records a Left end ({settleLeft}); LiveDuels.Settle's Locals line does too ({localsLeft}); "
                  + $"alley.finish is earned in one place ({string.Join(", ", earners)}), Brackets.PayFinish, called at the knockout ({inRecord}) and the title ({inFinish}) only ({calls} calls)",
                settleLeft && localsLeft && earners.Count == 1 && earners[0].StartsWith("Brackets.cs:") && payFinish.Contains("Earn(Ledger.AlleyFinish") && calls == 2 && inRecord && inFinish);
            // Part C's (the app): the duel's own end reaches RecordYours.
            Check($"source scan: DuelController.Brackets.cs's FinishBracketDuel passes the duel's own end to Brackets.RecordYours (`end: {appArg}`, from CareerDuelContext.EndOf, never a DuelEnd literal; a concession loses the bonus); "
                  + $"the scan refuses `end: DuelEnd.Natural`, `end: DuelEnd.Left`, an end held from a literal and no end ({scanRefuses})", appEnd && scanRefuses);
        }
    }
}
