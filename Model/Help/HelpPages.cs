using Topo.Model.Login;

namespace Topo.Model.Help
{
    // Which page of the Topo wiki documents each page of Topo. A page, or sub page, that has help has its own wiki page, so the help icon at
    // the top right of a page opens the wiki page for exactly that page. To document a new page: add its address here, then write the wiki
    // page.
    public static class HelpPages
    {
        // Where the help pages live. For now this is the wiki on TymonDomanko's fork, because the upstream wiki only takes edits from its
        // maintainer; point it back at https://github.com/NomisNostab/Topo-Blazor/wiki if the pages move there. The menu's own Help
        // link (NavMenuItems.HelpUrl) is separate and still opens the upstream wiki's front page.
        public const string WikiUrl = "https://github.com/TymonDomanko/Topo-Blazor/wiki";

        // The page's address within Topo (no leading slash, no query) and the wiki page that documents it. A wiki page's name is its web
        // address, so it uses hyphens for spaces and has no slash. Some pages are listed under more than one address, because the same
        // page is reached at different addresses in different versions of Topo's menu. The sign in page, Logout, Backup and Restore and
        // the pages that are not part of Topo (the template's counter and fetchdata) have no help page.
        private static readonly Dictionary<string, string> Pages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [""] = "Home-Page",
            ["index"] = "Home-Page",

            // Badgework
            ["oas"] = "OAS",
            ["oasprogress"] = "OAS-Progress",
            ["sia"] = "SIA",
            ["siaprogress"] = "SIA-Progress",
            ["milestone"] = "Milestone",
            ["milestoneprogress"] = "Milestone-Progress",
            ["awards"] = "Additional-Awards",
            ["readytosubmit"] = "Ready-to-Submit",

            // Reports
            ["members"] = "Members",
            ["program"] = "Program",
            ["logbook"] = "Logbook",
            ["wallchart"] = "Wallchart",
            ["attendance"] = "Attendance",
            ["approvals/approvals"] = "Approvals",
            ["approvals/pending"] = "Pending-Approvals",
            ["approvals/massaward"] = "Mass-Awarding",
            ["progress/progress"] = "Personal-Progress",
            ["scoutinghistory/member"] = "Scouting-History-Member",
            ["scoutinghistory/unit"] = "Scouting-History-Unit",
            ["sectionreport"] = "Section-Group-Report",
            ["badgeorder"] = "Badge-Order",

            // Tools
            ["patrolplanner"] = "Patrol-Planner",
            ["members/patrolplanner"] = "Patrol-Planner",
            ["signinsheet"] = "Sign-In-Sheet",
            ["programideas"] = "Program-Ideas",
            ["program/ideas"] = "Program-Ideas",
            ["programideas/proposed"] = "Proposed-Activities",
            ["program/proposed"] = "Proposed-Activities",
            ["programbuilder"] = "Program-Builder",

            // Settings
            ["settings"] = "Settings",
            ["diagnostics"] = "Diagnostics",
            ["logging"] = "Debug-Logs",
        };

        // Pages whose address ends in an id (a member's progress), by the part before the id
        private static readonly (string Prefix, string Page)[] Prefixes =
        {
            ("progress/details/", "Personal-Progress-Details"),
        };

        // Each login level has help of its own, with its own side menu in the wiki, so nobody is sent to help for pages they don't have. A
        // level's page is named after the leaders' page with the level in front ("Youth-OAS" beside "OAS"). These are the leaders' pages that
        // each of the other levels has its own version of: the pages in that level's menu (NavMenuItems).
        private const string CouncilPrefix = "Unit-Council-";
        private const string YouthPrefix = "Youth-";

        private static readonly string[] YouthPages =
        {
            "Home-Page", "SIA", "SIA-Progress", "OAS", "OAS-Progress", "Milestone", "Milestone-Progress", "Additional-Awards", "Logbook",
            "Personal-Progress", "Personal-Progress-Details", "Program", "Program-Ideas", "Wallchart", "Ready-to-Submit",
            "Scouting-History-Member", "Settings", "Diagnostics",
        };

        // The unit council's menu is everything in the youth one, and the unit's pages
        private static readonly string[] CouncilPages = YouthPages.Concat(new[]
        {
            "Approvals", "Pending-Approvals", "Mass-Awarding", "Members", "Patrol-Planner", "Proposed-Activities", "Program-Builder",
            "Sign-In-Sheet", "Attendance", "Section-Group-Report",
        }).ToArray();

        // The wiki page for a page's address within Topo ("members", "/members?x=1" and "Progress/Details/abc" all work), or null when the
        // page has none. A youth gets their own level's version, and on a page that isn't in their menu the front page of their level's help.
        public static string? PageFor(string? path, UserRole role = UserRole.Leader)
        {
            if (Find(Normalise(path), Pages, Prefixes) is not { } page)
            {
                return null;
            }
            return role switch
            {
                UserRole.UnitCouncilYouth => LevelPage(CouncilPrefix, CouncilPages, page),
                UserRole.PlainYouth => LevelPage(YouthPrefix, YouthPages, page),
                _ => page
            };
        }

        public static string? UrlFor(string? path, UserRole role = UserRole.Leader) =>
            PageFor(path, role) is { } page ? WikiUrl + "/" + page : null;

        // Every wiki page that should exist, once each: the checklist for writing the documentation
        public static IReadOnlyList<string> AllWikiPages =>
            Pages.Values.Concat(Prefixes.Select(p => p.Page))
                .Concat(CouncilPages.Select(p => LevelPage(CouncilPrefix, CouncilPages, p)))
                .Concat(YouthPages.Select(p => LevelPage(YouthPrefix, YouthPages, p)))
                .Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal).ToList();

        private static string LevelPage(string prefix, string[] levelPages, string page) =>
            prefix + page switch
            {
                // a youth has only their own history, so there is no member's and unit's to tell apart
                "Scouting-History-Member" => "Scouting-History",
                "Home-Page" => "Home",
                _ => levelPages.Contains(page) ? page : "Home"
            };

        private static string? Find(string key, Dictionary<string, string> pages, (string Prefix, string Page)[] prefixes)
        {
            if (pages.TryGetValue(key, out var page))
            {
                return page;
            }
            foreach (var (prefix, prefixPage) in prefixes)
            {
                if (key.Length > prefix.Length && key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return prefixPage;
                }
            }
            return null;
        }

        private static string Normalise(string? path)
        {
            var key = path ?? "";
            var cut = key.IndexOfAny(new[] { '?', '#' });
            if (cut >= 0)
            {
                key = key.Substring(0, cut);
            }
            return key.Trim().Trim('/');
        }
    }
}
