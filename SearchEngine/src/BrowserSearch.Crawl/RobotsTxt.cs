using System.Text.RegularExpressions;

namespace BrowserSearch.Crawl;

/// <summary>Parsed robots.txt for one product token.</summary>
public sealed class RobotsTxt
{
    private sealed record Rule(bool Allow, string Pattern, Regex Regex);

    private readonly List<Rule> _rules;

    private RobotsTxt(List<Rule> rules, IReadOnlyList<string> sitemaps, TimeSpan? crawlDelay, bool allowsAll, bool blocksAll)
    {
        _rules = rules;
        Sitemaps = sitemaps;
        CrawlDelay = crawlDelay;
        AllowsAll = allowsAll;
        BlocksAll = blocksAll;
    }

    public IReadOnlyList<string> Sitemaps { get; }
    public TimeSpan? CrawlDelay { get; }
    public bool AllowsAll { get; }
    public bool BlocksAll { get; }

    public static RobotsTxt AllowAll { get; } =
        new(new List<Rule>(), Array.Empty<string>(), null, true, false);

    public static RobotsTxt BlockAll { get; } =
        new(new List<Rule>(), Array.Empty<string>(), null, false, true);

    public static RobotsTxt Parse(string text, string productToken = "browsersearchbot")
    {
        if (string.IsNullOrWhiteSpace(text))
            return AllowAll;

        var groups = new List<(List<string> Agents, List<(bool Allow, string Pattern)> Rules, TimeSpan? Delay)>();
        var sitemaps = new List<string>();
        List<string> currentAgents = new();
        List<(bool Allow, string Pattern)> currentRules = new();
        TimeSpan? currentDelay = null;
        var inAgentBlock = false;

        void CloseGroup()
        {
            if (currentAgents.Count == 0)
                return;

            groups.Add((currentAgents, currentRules, currentDelay));
            currentAgents = new List<string>();
            currentRules = new List<(bool Allow, string Pattern)>();
            currentDelay = null;
        }

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine;
            var comment = line.IndexOf('#');
            if (comment >= 0)
                line = line[..comment];
            line = line.Trim();
            if (line.Length == 0)
            {
                inAgentBlock = false;
                continue;
            }

            var colon = line.IndexOf(':');
            if (colon <= 0)
                continue;

            var field = line[..colon].Trim().ToLowerInvariant();
            var value = line[(colon + 1)..].Trim();

            switch (field)
            {
                case "user-agent":
                    if (!inAgentBlock)
                    {
                        CloseGroup();
                        inAgentBlock = true;
                    }
                    currentAgents.Add(value.ToLowerInvariant());
                    break;

                case "allow":
                case "disallow":
                    inAgentBlock = false;
                    if (value.Length == 0 && field == "disallow")
                        break; // empty Disallow means: allow everything
                    currentRules.Add((field == "allow", value));
                    break;

                case "crawl-delay":
                    inAgentBlock = false;
                    if (double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var seconds) &&
                        seconds >= 0 && seconds <= 60)
                        currentDelay = TimeSpan.FromSeconds(seconds);
                    break;

                case "sitemap":
                    if (value.Length > 0)
                        sitemaps.Add(value);
                    break;
                default:
                    inAgentBlock = false;
                    break;
            }
        }

        CloseGroup();

        var token = productToken.ToLowerInvariant();
        var selected = groups.Where(g => g.Agents.Any(a => a.Contains(token))).ToList();
        if (selected.Count == 0)
            selected = groups.Where(g => g.Agents.Any(a => a == "*")).ToList();

        if (selected.Count == 0)
            return new RobotsTxt(new List<Rule>(), sitemaps, null, true, false);

        var rules = new List<Rule>();
        TimeSpan? delay = null;

        foreach (var group in selected)
        {
            delay ??= group.Delay;
            foreach (var (allow, pattern) in group.Rules)
            {
                if (string.IsNullOrWhiteSpace(pattern))
                    continue;

                rules.Add(new Rule(allow, pattern, BuildRegex(pattern)));
            }
        }

        return new RobotsTxt(rules, sitemaps, delay, false, false);
    }

    /// <summary>Longest matching rule wins; Allow wins a tie. No rule means allowed.</summary>
    public bool IsAllowed(string pathAndQuery)
    {
        if (BlocksAll)
            return false;
        if (AllowsAll || _rules.Count == 0)
            return true;

        Rule? best = null;
        foreach (var rule in _rules)
        {
            if (!rule.Regex.IsMatch(pathAndQuery))
                continue;

            if (best is null || rule.Pattern.Length > best.Pattern.Length ||
                (rule.Pattern.Length == best.Pattern.Length && rule.Allow))
                best = rule;
        }

        return best is null || best.Allow;
    }

    private static Regex BuildRegex(string pattern)
    {
        var anchored = pattern.EndsWith('$');
        if (anchored)
            pattern = pattern[..^1];

        var escaped = Regex.Escape(pattern).Replace("\\*", ".*");
        var suffix = anchored ? "$" : string.Empty;
        return new Regex("^" + escaped + suffix, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    }
}
