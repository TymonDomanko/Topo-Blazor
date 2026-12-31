using Topo.Model.Program;

namespace TopoReportFunctionTest
{
    [TestClass]
    public class ProgramIdeasPage
    {
        [TestMethod]
        public void TheOnlyCalendarStartsSelected()
        {
            var model = new ProgramIdeasPageViewModel { Calendars = new Dictionary<string, string> { ["cal-1"] = "Scout Unit" } };

            model.SelectStartingCalendars(null);

            CollectionAssert.AreEqual(new[] { "cal-1" }, model.SelectedCalendars);
        }

        [TestMethod]
        public void SeveralCalendarsOrNoneAreLeftForThePersonToChoose()
        {
            var several = new ProgramIdeasPageViewModel { Calendars = new Dictionary<string, string> { ["a"] = "A", ["b"] = "B" } };
            several.SelectStartingCalendars(null);
            Assert.AreEqual(0, several.SelectedCalendars.Length);

            var none = new ProgramIdeasPageViewModel();
            none.SelectStartingCalendars(null);
            Assert.AreEqual(0, none.SelectedCalendars.Length);
        }

        [TestMethod]
        public void TheGroupCalendarStartsSelectedWithTheOnlyUnit()
        {
            var one = new ProgramIdeasPageViewModel { Calendars = new Dictionary<string, string> { ["group-1"] = "Group", ["a"] = "A" } };
            one.SelectStartingCalendars("group-1");
            CollectionAssert.AreEquivalent(new[] { "group-1", "a" }, one.SelectedCalendars);

            var several = new ProgramIdeasPageViewModel { Calendars = new Dictionary<string, string> { ["group-1"] = "Group", ["a"] = "A", ["b"] = "B" } };
            several.SelectStartingCalendars("group-1");
            CollectionAssert.AreEqual(new[] { "group-1" }, several.SelectedCalendars);
        }
    }
}
