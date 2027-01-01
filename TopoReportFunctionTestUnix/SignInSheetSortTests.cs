using Newtonsoft.Json;
using Topo.Model.Members;
using Topo.Model.Program;
using Topo.Services;

namespace TopoReportFunctionTest
{
    // The sign in sheet's sort order: what each choice does to the people and the groups they are listed in
    [TestClass]
    public class SignInSheetSortTests
    {
        [TestInitialize]
        public void SetUp()
        {
            SetEnvironment.SetSyncfusionLicense();
        }

        private static List<MemberListModel> People()
        {
            MemberListModel Person(string id, string first, string last, string patrol, string duty, int adult = 0, string section = "scout") =>
                new MemberListModel { id = id, first_name = first, last_name = last, patrol_name = patrol, patrol_duty = duty, isAdultLeader = adult, section = section };
            return new List<MemberListModel>
            {
                Person("1", "Zoe", "Archer", "Eagles", "PL"),
                Person("2", "Ben", "Young", "Hawks", ""),
                Person("3", "Ben", "Moss", "Eagles", ""),
                Person("4", "Cal", "Quinn", "", "UL"),
                Person("5", "Kim", "Baker", "", "", adult: 1),
                Person("6", "Amy", "Zane", "", "", adult: 1),
            };
        }

        private static string Listed(List<MemberListModel> people, SignInSheetSort sort) =>
            string.Join(" | ", SignInSheetLayout.GetGroups(people, SignInSheetLayout.GetDisplayNames(people, false), sort)
                .Select(g => $"{g.Heading}:{string.Join(",", g.Members.Select(m => m.id))}"));

        [TestMethod]
        [DataRow(SignInSheetSort.Topo, ":4,1,3,2 | Leaders:6,5")]
        [DataRow(SignInSheetSort.Terrain, ":6,3,2,4,5,1")]
        [DataRow(SignInSheetSort.FirstName, ":3,2,4,1 | Leaders:6,5")]
        [DataRow(SignInSheetSort.Surname, ":1,3,4,2 | Leaders:5,6")]
        public void EachChoiceOrdersThePeople(SignInSheetSort sort, string expected)
        {
            Assert.AreEqual(expected, Listed(People(), sort));
        }

        [TestMethod]
        public void OnlyTerrainsOrderPutsTheSectionsInOneList()
        {
            var people = People();
            people[1].section = "cub";
            Assert.AreEqual(":6,3,2,4,5,1", Listed(people, SignInSheetSort.Terrain));
            Assert.AreEqual("Cubs:2 | Scouts:3,4,1 | Leaders:6,5", Listed(people, SignInSheetSort.FirstName));
        }

        [TestMethod]
        public void TerrainsOrderWithNoOneHasNoGroups()
        {
            Assert.AreEqual("", Listed(new List<MemberListModel>(), SignInSheetSort.Terrain));
        }

        [TestMethod]
        public void OptionsSavedBeforeThereWasAChoiceKeepToposOrder()
        {
            Assert.AreEqual(SignInSheetSort.Topo, JsonConvert.DeserializeObject<SignInSheetOptions>("{\"UseFullNames\":true}")!.Sort);
        }

        [TestMethod]
        public void EveryOrderCanBeChosen()
        {
            CollectionAssert.AreEquivalent(Enum.GetValues<SignInSheetSort>(), SignInSheetLayout.SortChoices.Select(c => c.Sort).ToArray());
        }

        [TestMethod]
        public void TheReportListsPeopleInTheOrderChosen()
        {
            var options = new SignInSheetOptions { UseFullNames = true, Sort = SignInSheetSort.Terrain };
            var sheet = new ReportService().GenerateSignInSheetWorkbook(People(), "Group", "scout", "Unit", "Camp", options).Worksheets[0];
            var column = Enumerable.Range(1, sheet.UsedRange.LastRow).Select(r => sheet.Range[r, 1].Text?.Trim()).ToList();
            var names = column.Skip(column.IndexOf("Name") + 1).Where(t => !string.IsNullOrEmpty(t)).Take(6).ToList();
            CollectionAssert.AreEqual(new[] { "Amy Zane", "Ben Moss", "Ben Young", "Cal Quinn", "Kim Baker", "Zoe Archer" }, names);
        }
    }
}
