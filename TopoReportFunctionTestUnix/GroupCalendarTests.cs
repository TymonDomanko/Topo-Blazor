using System.Text.Json;
using Topo.Model.Defaults;
using Topo.Model.Program;

namespace TopoReportFunctionTest
{
    [TestClass]
    public class GroupCalendarTests
    {
        private static GetCalendarsResultModel Calendars(bool groupOn) => new GetCalendarsResultModel
        {
            own_calendars = new[]
            {
                new Own_Calendars { id = "group-1", type = "group", title = "1st Example", selected = groupOn },
                new Own_Calendars { id = "unit-1", type = "unit", title = "Scout Unit", selected = true },
                new Own_Calendars { id = "unit-2", type = "unit", title = "Cub Unit", selected = false }
            },
            other_calendars = new[]
            {
                new Other_Calendars { id = "other-1", title = "District", selected = true },
                new Other_Calendars { id = "other-2", title = "Region", selected = false }
            }
        };

        [TestMethod]
        public void TheGroupCalendarIsListedAndTickedEvenWhenItIsOffInTerrain()
        {
            var choices = CalendarChoices.ToRead(Calendars(groupOn: false), "group-1");

            CollectionAssert.AreEquivalent(new[] { "group-1", "unit-1", "other-1" }, choices.Keys);
            CollectionAssert.AreEqual(new[] { "group-1" }, CalendarChoices.StartTicked(choices, "group-1"));
        }

        [TestMethod]
        public void NotIncludedItIsListedOnlyWhenOnInTerrainAndNeverTicked()
        {
            Assert.IsFalse(CalendarChoices.ToRead(Calendars(groupOn: false), null).ContainsKey("group-1"));

            var on = CalendarChoices.ToRead(Calendars(groupOn: true), null);
            Assert.IsTrue(on.ContainsKey("group-1"));
            Assert.AreEqual(0, CalendarChoices.StartTicked(on, null).Length);
        }

        [TestMethod]
        public void NothingIsListedOrTickedWhenTheCalendarsCouldNotBeRead()
        {
            var choices = CalendarChoices.ToRead(null, "group-1");

            Assert.AreEqual(0, choices.Count);
            Assert.AreEqual(0, CalendarChoices.StartTicked(choices, "group-1").Length);
        }

        [TestMethod]
        public void SettingsSavedBeforeThereWasAChoiceIncludeIt()
        {
            Assert.IsTrue(JsonSerializer.Deserialize<UserDefaults>("{\"UseFullNames\":true}")!.IncludeGroupCalendar);
        }
    }
}
