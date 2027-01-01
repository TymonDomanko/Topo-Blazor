using System.Text;
using Topo.Model.Login;

namespace Topo.Model.Diagnostics
{
    // One line of the Diagnostics page. More than one value shows as a line each.
    public record DiagnosticsRow(string Label, params string[] Values);

    public record DiagnosticsSection(string Title, IReadOnlyList<DiagnosticsRow> Rows);

    // What the Diagnostics page says about the signed-in person. People send it to whoever is helping them, so it never has a name (theirs,
    // their group's or their units'), a member number, an id or a sign in token in it.
    public static class DiagnosticsReport
    {
        // youthMenu: whether Topo is showing them the youth menu, which is decided separately at sign in (see LoginService)
        public static DiagnosticsSection RoleSection(IEnumerable<Profile>? profiles, IReadOnlyList<MemberUnit>? units, bool youthMenu)
        {
            var profileList = (profiles ?? Array.Empty<Profile>()).ToList();
            var (role, reason) = UserRoles.Decide(profileList, units);
            var groupRoles = profileList.SelectMany(p => p.group?.roles ?? Array.Empty<string>()).Distinct().ToList();
            var why = WhyText(reason);
            if (units == null)
            {
                why += ". Terrain did not give your units, so this may be wrong";
            }
            return new DiagnosticsSection("Your role", new[]
            {
                new DiagnosticsRow("Role", RoleText(role)),
                new DiagnosticsRow("Why", why),
                new DiagnosticsRow("Menu Topo gives you", youthMenu ? "Youth" : "Leader"),
                new DiagnosticsRow("Group leader in Terrain", groupRoles.Contains("group-leader") ? "Yes" : "No"),
                new DiagnosticsRow("Terrain group roles", OrNone(groupRoles.Select(GroupRoleText))),
                new DiagnosticsRow("Terrain unit roles", OrNone(UnitLines(profileList, units)))
            });
        }

        // The sections as text, for the clipboard
        public static string ToText(IEnumerable<DiagnosticsSection> sections)
        {
            var text = new StringBuilder("Topo diagnostics\n");
            foreach (var section in sections)
            {
                text.Append('\n').Append(section.Title).Append('\n');
                foreach (var row in section.Rows)
                {
                    text.Append(row.Label).Append(": ").Append(string.Join("; ", row.Values)).Append('\n');
                }
            }
            return text.ToString();
        }

        // "Chrome 143 on Windows", from the browser's user agent
        public static string BrowserText(string? userAgent)
        {
            var agent = userAgent ?? "";
            // Edge and Opera also say Chrome, and Chrome also says Safari, so the order matters
            var browsers = new (string Name, string Marker)[]
            {
                ("Edge", "Edg/"), ("Edge", "EdgA/"), ("Edge", "EdgiOS/"), ("Opera", "OPR/"), ("Samsung Internet", "SamsungBrowser/"),
                ("Firefox", "Firefox/"), ("Firefox", "FxiOS/"), ("Chrome", "CriOS/"), ("Chrome", "Chrome/"), ("Safari", "Version/")
            };
            var browser = "Unknown browser";
            foreach (var (name, marker) in browsers)
            {
                var at = agent.IndexOf(marker, StringComparison.Ordinal);
                if (at >= 0)
                {
                    var version = new string(agent.Substring(at + marker.Length).TakeWhile(char.IsDigit).ToArray());
                    browser = $"{name} {version}".Trim();
                    break;
                }
            }
            // Android also says Linux, and iPhones also say Mac OS X
            var systems = new (string Name, string Marker)[]
            {
                ("Android", "Android"), ("iPhone", "iPhone"), ("iPad", "iPad"), ("Windows", "Windows"), ("ChromeOS", "CrOS"), ("Mac", "Macintosh"), ("Linux", "Linux")
            };
            var system = systems.FirstOrDefault(s => agent.Contains(s.Marker, StringComparison.Ordinal)).Name;
            return system == null ? browser : $"{browser} on {system}";
        }

        // "Australia/Sydney (UTC+11)"
        public static string TimeZoneText(string id, TimeSpan offset)
        {
            var sign = offset < TimeSpan.Zero ? "-" : "+";
            var minutes = offset.Minutes == 0 ? "" : $":{Math.Abs(offset.Minutes):00}";
            return $"{id} (UTC{sign}{Math.Abs(offset.Hours)}{minutes})";
        }

        private static string RoleText(UserRole role) => role switch
        {
            UserRole.Leader => "Leader",
            UserRole.UnitCouncilYouth => "Unit Council youth",
            _ => "Youth"
        };

        private static string WhyText(UserRoleReason reason) => reason switch
        {
            UserRoleReason.AdultLeaderDuty => "You have the adult leader duty in a unit",
            UserRoleReason.GroupRoleInNoYouthUnit => "You have a group leader role and are not a youth member of a unit",
            UserRoleReason.GroupRoleOnly => "You have a group leader role",
            UserRoleReason.OnUnitCouncil => "You are a youth member on the unit council",
            _ => "You are a youth member and not on the unit council"
        };

        // One line for each unit: "Scouts: Adult leader, on the unit council". A unit goes by its section, not its name.
        private static IEnumerable<string> UnitLines(List<Profile> profiles, IReadOnlyList<MemberUnit>? units)
        {
            var profileUnits = profiles.Where(p => p.unit != null).Select(p => p.unit!).ToList();
            var ids = (units ?? Array.Empty<MemberUnit>()).Select(u => u.id).Concat(profileUnits.Select(u => u.id)).Distinct().ToList();
            var seen = new Dictionary<string, int>();
            foreach (var id in ids)
            {
                var own = units?.FirstOrDefault(u => u.id == id);
                var inProfiles = profileUnits.Where(u => u.id == id).ToList();
                var roles = inProfiles.SelectMany(u => u.roles ?? Array.Empty<string>()).Distinct().ToList();

                var words = new List<string>();
                if (!string.IsNullOrEmpty(own?.duty))
                {
                    words.Add(Words(own.duty));
                }
                // unit-member says no more than the duty does
                words.AddRange(roles.Where(r => r != "unit-council" && (r != "unit-member" || words.Count == 0)).Select(Words));
                if (own?.unit_council == true || roles.Contains("unit-council"))
                {
                    words.Add(words.Count == 0 ? "On the unit council" : "on the unit council");
                }

                var section = SectionText(own?.section ?? inProfiles.FirstOrDefault()?.section);
                seen[section] = seen.GetValueOrDefault(section) + 1;
                var name = seen[section] == 1 ? section : $"{section} ({seen[section]})";
                yield return $"{name}: {(words.Count == 0 ? "No role" : string.Join(", ", words.Distinct(StringComparer.OrdinalIgnoreCase)))}";
            }
        }

        private static string SectionText(string? section) => section?.ToLowerInvariant() switch
        {
            "joey" => "Joeys",
            "cub" => "Cubs",
            "scout" => "Scouts",
            "venturer" => "Venturers",
            "rover" => "Rovers",
            _ => "Other unit"
        };

        private static string GroupRoleText(string role) => role.StartsWith("support-leader-group-", StringComparison.Ordinal) ? "Group support leader" : Words(role);

        // adult_leader and group-leader read as "Adult leader" and "Group leader". A role with a number in it might hold an id, so it isn't spelt out.
        private static string Words(string role)
        {
            if (role.Length == 0 || role.Any(char.IsDigit))
            {
                return "Another role";
            }
            var words = role.Replace('_', ' ').Replace('-', ' ');
            return char.ToUpperInvariant(words[0]) + words.Substring(1);
        }

        private static string[] OrNone(IEnumerable<string> values)
        {
            var list = values.Distinct().ToArray();
            return list.Length == 0 ? new[] { "None" } : list;
        }
    }
}
