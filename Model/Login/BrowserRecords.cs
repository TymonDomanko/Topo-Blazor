namespace Topo.Model.Login
{
    // Which of the things Topo keeps in the browser's local storage are about people, by their keys
    public static class BrowserRecords
    {
        private const string RosterPrefix = "SectionReportRoster_";
        private const string ApprovalsSuffix = "_ApprovalsList";

        // What someone saved or typed in, which Terrain can't give back. It is only removed when they ask.
        public static bool IsSavedWork(string key) => IsNamed(key) || Starts(key, "SectionReportNotLeaders_") || Starts(key, "SectionReportLeaderStatus_")
            || key.EndsWith("_MemberGenders", StringComparison.Ordinal);

        // The saved work with names in it, in words, such as "2 section report rosters"; empty when there is none
        public static List<string> Describe(IEnumerable<string> keys)
        {
            var all = keys.ToList();
            var found = new List<string>();
            Add(found, all.Count(IsRoster), "section report roster", "section report rosters");
            Add(found, all.Count(IsApprovals), "approvals list", "approvals lists");
            return found;
        }

        private static void Add(List<string> found, int count, string one, string many)
        {
            if (count > 0)
            {
                found.Add($"{count} {(count == 1 ? one : many)}");
            }
        }

        private static bool IsNamed(string key) => IsRoster(key) || IsApprovals(key);

        private static bool IsRoster(string key) => Starts(key, RosterPrefix);

        private static bool IsApprovals(string key) => key.EndsWith(ApprovalsSuffix, StringComparison.Ordinal);

        private static bool Starts(string key, string prefix) => key.StartsWith(prefix, StringComparison.Ordinal);
    }
}
