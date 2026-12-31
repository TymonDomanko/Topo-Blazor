using System.Text.Json;
using Topo.Model.Login;
using Topo.Model.Program;
using Topo.Model.ProgramBuilder;

namespace TopoReportFunctionTest
{
    // The group's activities and joint nights in the Program Builder, with made-up units
    [TestClass]
    public class ProgramBuilderSharedTests
    {
        private static readonly DateTime Now = new DateTime(2026, 1, 20);
        private static readonly DateTime Night = new DateTime(2026, 2, 4);

        private static ProgramDraft Draft() => new ProgramDraft
        {
            UnitName = "Scouts", Start = new DateTime(2026, 1, 28), End = new DateTime(2026, 4, 1), MeetingDay = DayOfWeek.Wednesday,
            DefaultLocation = "Hall", DefaultLeader = "Alex", DefaultChallengeArea = "outdoors", DutyPatrols = new List<string> { "Red", "Blue" }, FirstDutyPatrol = "Red"
        };

        private static GetEventResultModel Evt(string id, string title, DateTime day, string owner = "unit", string location = "Park", int nights = 0, string status = "planned") => new GetEventResultModel
        {
            id = id, title = title, start_datetime = day.Date.AddHours(18), end_datetime = day.Date.AddDays(nights).AddHours(20), owner_type = owner, owner_id = owner + "-1", location = location, status = status,
            challenge_area = "community", organisers = new[] { new Organiser { id = "g1", first_name = "Gail" } }, review = new Review { scout_method_elements = new[] { "learn_by_doing" } }
        };

        private static TerrainContext Context(bool groupLeader = false, string unit = "scouts") => new TerrainContext
        {
            UnitId = unit, UnitName = unit, GroupId = "group-1", CanEditGroup = groupLeader, UserId = "a1", UserName = "Alex A", UtcOffset = _ => TimeSpan.Zero,
            Leaders = unit == "scouts" ? new List<TerrainLeader> { new TerrainLeader { Id = "a1", FirstName = "Alex" }, new TerrainLeader { Id = "b1", FirstName = "Bo" } }
                : new List<TerrainLeader> { new TerrainLeader { Id = "a1", FirstName = "Alex" } }
        };

        private static ProgramRow Row(string activity) => new ProgramRow { Activity = activity, ScoutMethod = new List<string> { "learn_by_doing" } };

        private static string Key(DateTime day) => ProgramPlanner.NightKey(day);

        [TestMethod]
        public void AGroupEventIsShownOnItsDateAsTerrainHasIt()
        {
            var draft = Draft();
            draft.NightEdits[Key(Night)] = Row("Canoeing");
            var events = new[] { Evt("g-same", "Group Dinner", Night, "group"), Evt("g-free", "Parade", Night.AddDays(7), "group", location: ""), Evt("g-camp", "Group Camp", new DateTime(2026, 2, 20), "group", nights: 2) };
            ProgramFill.Apply(draft, events, groupRead: true);

            // beside the unit's own on a night that has one, on the night itself when it is free
            Assert.AreEqual("Canoeing", draft.NightEdits[Key(Night)].Activity);
            Assert.IsTrue(draft.Extras.Any(e => e.TerrainEventId == "g-same" && e.ForGroup && e.Date == Night));
            Assert.AreEqual("g-free", draft.NightEdits[Key(Night.AddDays(7))].TerrainEventId);
            Assert.AreEqual(new DateTime(2026, 2, 22), draft.Extras.Single(e => e.TerrainEventId == "g-camp").EndDate);

            // the unit's usual place, leader and times are not put on it, and it takes no patrol's turn
            draft.NightStart = "17:00";
            var parade = ProgramTerrain.Events(draft).Single(e => e.Title == "Parade");
            Assert.AreEqual("", parade.Location);
            Assert.AreEqual("Gail", parade.Leader);
            Assert.AreEqual(18, parade.Start.Hour);
            Assert.AreEqual("", parade.DutyPatrol);
            var nights = ProgramPlanner.Nights(draft);
            CollectionAssert.AreEqual(new[] { "Red", "Blue", "", "Red" }, nights.Take(4).Select(n => n.Duty).ToList());
            Assert.AreEqual("", ProgramLayout.Build(draft).Rows.Single(r => r.Activity == "Parade").Location);

            // doing it again changes nothing
            var before = JsonSerializer.Serialize(draft);
            Assert.AreEqual((0, 0), ProgramFill.Apply(draft, events, groupRead: true));
            Assert.AreEqual(before, JsonSerializer.Serialize(draft));
        }

        [TestMethod]
        public void PushingNeverChangesAGroupEventForAnyoneButAGroupLeader()
        {
            var draft = Draft();
            draft.NightEdits[Key(Night)] = Row("Canoeing");
            var events = new[] { Evt("g1", "Group Dinner", Night, "group"), Evt("g2", "Parade", Night.AddDays(7), "group") };

            // before it has been read in, the unit's night is added beside the group's that day, not matched with it
            var plan = ProgramPush.Build(draft, events, Context(), Now, true);
            Assert.AreEqual("Canoeing", plan.Items.Single().Event.Title);
            Assert.AreEqual(0, plan.Updates.Count);
            StringAssert.Contains(JsonSerializer.Serialize(plan.Items[0].Body["event_type"]), "\"unit\"");

            ProgramFill.Apply(draft, events, groupRead: true);
            foreach (var row in draft.NightEdits.Values.Concat(draft.Extras).Where(r => r.ForGroup))
            {
                row.Location = "Somewhere else";
                row.StartTime = "10:00";
            }
            plan = ProgramPush.Build(draft, events, Context(), Now, true);
            Assert.AreEqual(0, plan.Updates.Count);
            Assert.AreEqual("Canoeing", plan.Items.Single().Event.Title);
            // even a group leader
            Assert.AreEqual(2, ProgramPush.Build(draft, events, Context(groupLeader: true), Now, true).Updates.Count);
        }

        [TestMethod]
        public void AGroupEventIsKeptAsTerrainHasItAndGoesWhenItGoes()
        {
            var draft = Draft();
            ProgramFill.Apply(draft, new[] { Evt("g1", "Parade", Night, "group"), Evt("g2", "Dinner", Night.AddDays(7), "group") }, groupRead: true);
            draft.NightEdits[Key(Night)].Skipped = true;

            // changed where it is, and moved to another day that has something
            draft.NightEdits[Key(Night.AddDays(14))] = Row("Knots");
            ProgramFill.Apply(draft, new[] { Evt("g1", "Big Parade", Night, "group"), Evt("g2", "Dinner", Night.AddDays(14), "group") }, groupRead: true);
            Assert.AreEqual("Big Parade", draft.NightEdits[Key(Night)].Activity);
            Assert.IsTrue(draft.NightEdits[Key(Night)].Skipped);
            Assert.AreEqual("", draft.NightEdits[Key(Night.AddDays(7))].Activity);
            Assert.AreEqual(Night.AddDays(14), draft.Extras.Single(e => e.TerrainEventId == "g2").Date);

            // not taken to be gone when the group's calendar was not read
            ProgramFill.Apply(draft, new GetEventResultModel[0], groupRead: false);
            Assert.AreEqual(1, draft.Extras.Count);
            ProgramFill.Apply(draft, new GetEventResultModel[0], groupRead: true);
            Assert.AreEqual(0, draft.Extras.Count);
            Assert.AreEqual("", draft.NightEdits[Key(Night)].Activity);
            Assert.AreEqual("Knots", draft.NightEdits[Key(Night.AddDays(14))].Activity);
        }

        [TestMethod]
        public void AGroupLeadersOwnChangeIsKeptAndAnothersIsTakenUp()
        {
            var draft = Draft();
            ProgramFill.Apply(draft, new[] { Evt("g1", "Parade", Night, "group"), Evt("g2", "Dinner", Night.AddDays(7), "group") }, true, true);
            draft.NightEdits[Key(Night)].Activity = "My Parade";
            var now = new[] { Evt("g1", "Their Parade", Night, "group"), Evt("g2", "Their Dinner", Night.AddDays(7), "group") };
            ProgramFill.Apply(draft, now, true, true);
            Assert.AreEqual("My Parade", draft.NightEdits[Key(Night)].Activity);
            Assert.AreEqual("Their Dinner", draft.NightEdits[Key(Night.AddDays(7))].Activity);

            var update = ProgramPush.Build(draft, now, Context(groupLeader: true), Now, true).Updates.Single();
            Assert.AreEqual("g1", update.EventId);
            Assert.AreEqual("the group's calendar", update.Calendar);
        }

        [TestMethod]
        public void AnActivityForTheGroupGoesOnTheGroupsCalendarOnce()
        {
            var draft = Draft();
            draft.NightEdits[Key(Night)] = Row("Parade");
            draft.NightEdits[Key(Night)].ForGroup = true;

            Assert.AreEqual(0, ProgramPush.Build(draft, new GetEventResultModel[0], Context(), Now, true).Items.Count);
            Assert.AreEqual(0, ProgramPush.Build(draft, new GetEventResultModel[0], Context(true), Now, false).Items.Count);
            // another leader added it first
            var already = ProgramPush.Build(draft, new[] { Evt("g1", "parade", Night, "group") }, Context(true), Now, true);
            Assert.IsFalse(already.HasWork);
            Assert.AreEqual(1, already.Skipped.Count);

            var plan = ProgramPush.Build(draft, new[] { Evt("u1", "Parade", Night) }, Context(true), Now, true);
            var item = plan.Items.Single();
            Assert.AreEqual("{\"type\":\"group\",\"id\":\"group-1\"}", JsonSerializer.Serialize(item.Body["event_type"]));
            var result = new ProgramPushResult { Items = plan.Items };
            item.Outcome = ProgramPushOutcome.Sent;
            ProgramPush.MatchCreated(result, new[] { Evt("u2", "Parade", Night), Evt("g1", "Parade", Night, "group") }, plan.ExistingIds, draft);
            var kept = draft.NightEdits[Key(Night)];
            Assert.AreEqual("g1", kept.TerrainEventId);
            Assert.AreEqual("Hall|Alex|outdoors|19:00", $"{kept.Location}|{kept.Leader}|{kept.ChallengeArea}|{kept.StartTime}");
        }

        [TestMethod]
        public void AGroupEventCanOnlyBeMovedByAGroupLeaderAndIsNotPutBackInTheIdeas()
        {
            var draft = Draft();
            ProgramFill.Apply(draft, new[] { Evt("g1", "Parade", Night, "group") }, true);
            draft.NightEdits[Key(Night.AddDays(7))] = Row("Knots");
            draft.Ideas.Add(new ProgramIdea { Id = "i", Title = "Chess" });
            Assert.IsFalse(ProgramIdeas.Move(draft, Night, Night.AddDays(7)));
            Assert.IsFalse(ProgramIdeas.Move(draft, Night.AddDays(7), Night));
            Assert.IsFalse(ProgramIdeas.Assign(draft, "i", Night));
            Assert.IsFalse(ProgramIdeas.Unassign(draft, Night));
            Assert.IsTrue(ProgramIdeas.Move(draft, Night, Night.AddDays(7), true));
            var moved = draft.NightEdits[Key(Night.AddDays(7))];
            Assert.IsTrue(moved.ForGroup);
            Assert.AreEqual("18:00", moved.StartTime);
            Assert.IsFalse(draft.NightEdits[Key(Night)].ForGroup);
            Assert.AreEqual("", draft.NightEdits[Key(Night)].StartTime);
        }

        private static JointUnit Cubs(params GetEventResultModel[] events) => new JointUnit { Context = Context(unit: "cubs"), Events = events.ToList() };

        [TestMethod]
        public void AJointNightGoesOnBothCalendarsAndChangesGoToBoth()
        {
            var draft = Draft();
            var row = draft.NightEdits[Key(Night)] = Row("Campfire");
            row.Leader = "Bo";
            row.Joint["cubs"] = "";

            var plan = ProgramPush.Build(draft, new GetEventResultModel[0], Context(), Now, true);
            ProgramJoint.AddTo(plan, draft, new GetEventResultModel[0], Context(), new[] { Cubs(Evt("c0", "Games", Night)) }, Now);
            Assert.AreEqual(2, plan.Items.Count);
            var copy = plan.Items.Single(i => i.JointUnitId == "cubs");
            Assert.AreEqual("{\"type\":\"unit\",\"id\":\"cubs\"}", JsonSerializer.Serialize(copy.Body["event_type"]));
            // no patrol of this unit's in their description, and Bo is no leader there, so it is under the one adding it
            Assert.AreEqual("", copy.Body["description"]);
            CollectionAssert.AreEqual(new[] { "a1" }, (string[])copy.Body["organisers"]!);
            StringAssert.Contains(plan.Notes.Single(), "Games");

            GetEventResultModel Made(string id) => new GetEventResultModel
            {
                id = id, title = "Campfire", owner_type = "unit", status = "planned", start_datetime = Night.AddHours(19), end_datetime = Night.AddHours(21), location = "Hall", challenge_area = "outdoors",
                organisers = new[] { new Organiser { id = "b1", first_name = "Bo" } }, review = new Review { scout_method_elements = new[] { "learn_by_doing" } },
                description = id == "s1" ? ProgramDescription.Compose("", "Blue") : ""
            };
            var result = new ProgramPushResult { Items = plan.Items };
            foreach (var item in result.Items)
            {
                item.Outcome = ProgramPushOutcome.Sent;
            }
            ProgramPush.MatchCreated(result, new[] { Made("s1") }, plan.ExistingIds, draft);
            ProgramJoint.Match(result, "cubs", new[] { Evt("c0", "Games", Night), Made("c1") }, plan.ExistingIds, draft);
            Assert.IsTrue(result.Items.All(i => i.Outcome == ProgramPushOutcome.Created));
            Assert.AreEqual("s1", row.TerrainEventId);
            Assert.AreEqual("c1", row.Joint["cubs"]);

            ProgramPushPlan Again(GetEventResultModel mine, params GetEventResultModel[] theirs)
            {
                var again = ProgramPush.Build(draft, new[] { mine }, Context(), Now, true);
                ProgramJoint.AddTo(again, draft, new[] { mine }, Context(), new[] { Cubs(theirs) }, Now);
                return again;
            }
            Assert.IsFalse(Again(Made("s1"), Made("c1")).HasWork);
            row.Location = "Beach";
            CollectionAssert.AreEquivalent(new[] { "s1", "c1" }, Again(Made("s1"), Made("c1")).Updates.Select(u => u.EventId).ToList());

            // gone from the other calendar: it is said, and is not joint any more, rather than added again
            var gone = Again(Made("s1"));
            Assert.AreEqual(0, gone.Items.Count);
            Assert.AreEqual(1, gone.Skipped.Count);
            Assert.AreEqual(0, row.Joint.Count);
        }

        [TestMethod]
        public void ACopyIsNotAddedTwiceNorWithoutTheUnitsOwn()
        {
            var draft = Draft();
            var row = draft.NightEdits[Key(Night)] = Row("Campfire");
            row.Joint["cubs"] = "";
            var own = new GetEventResultModel[0];
            var plan = ProgramPush.Build(draft, own, Context(), Now, true);
            ProgramJoint.AddTo(plan, draft, own, Context(), new[] { Cubs(Evt("c1", "campfire", Night)) }, Now);
            Assert.AreEqual(1, plan.Items.Count);
            Assert.AreEqual("c1", plan.Updates.Single().EventId);
            Assert.AreEqual("c1", row.Joint["cubs"]);

            // the unit's own can't be added, so nor is a copy; and a calendar that could not be read is left alone
            row.Joint["cubs"] = "";
            row.ScoutMethod.Clear();
            plan = ProgramPush.Build(draft, own, Context(), Now, true);
            ProgramJoint.AddTo(plan, draft, own, Context(), new[] { Cubs() }, Now);
            Assert.IsFalse(plan.HasWork);
            row.ScoutMethod.Add("learn_by_doing");
            plan = ProgramPush.Build(draft, own, Context(), Now, true);
            ProgramJoint.AddTo(plan, draft, own, Context(), new[] { new JointUnit { Context = Context(unit: "cubs") } }, Now);
            Assert.AreEqual(1, plan.Items.Count);
            Assert.AreEqual(1, plan.Skipped.Count);
        }

        [TestMethod]
        public async Task ARefusedCopySaysWhichCalendar()
        {
            var draft = Draft();
            draft.NightEdits[Key(Night)] = Row("Campfire");
            draft.NightEdits[Key(Night)].Joint["cubs"] = "";
            var plan = ProgramPush.Build(draft, new GetEventResultModel[0], Context(), Now, true);
            ProgramJoint.AddTo(plan, draft, new GetEventResultModel[0], Context(), new[] { Cubs() }, Now);
            var result = await ProgramPush.Run(plan.Items, i => Task.FromResult(new TerrainWriteResult { StatusCode = i.JointUnitId == "" ? 204 : 403 }));
            Assert.AreEqual(1, result.SentCount);
            StringAssert.Contains(result.Stopped, "cubs's calendar");
        }

        [TestMethod]
        public void TheOtherUnitsProgramKnowsItIsJointAndTakesUpChanges()
        {
            var scouts = Draft();
            var theirs = scouts.NightEdits[Key(Night)] = Row("Campfire");
            theirs.TerrainEventId = "s1";
            theirs.Joint["cubs"] = "c1";

            var cubs = Draft();
            var events = new[] { Evt("c1", "Campfire", Night) };
            ProgramFill.Apply(cubs, events, true);
            ProgramJoint.LinkFrom(cubs, "cubs", new Dictionary<string, ProgramDraft> { ["scouts"] = scouts });
            ProgramFill.MarkRead(cubs, events);
            Assert.AreEqual("s1", cubs.NightEdits[Key(Night)].Joint["scouts"]);

            // moved to another day from the other program: it moves here, still joint
            ProgramFill.Apply(cubs, new[] { Evt("c1", "Bonfire", Night.AddDays(7)) }, true);
            var moved = cubs.NightEdits[Key(Night.AddDays(7))];
            Assert.AreEqual("Bonfire", moved.Activity);
            Assert.AreEqual("s1", moved.Joint["scouts"]);
            Assert.AreEqual("", cubs.NightEdits[Key(Night)].Activity);

            // deleted from the other program: the activity stays, with nothing in Terrain behind it
            ProgramFill.Apply(cubs, new GetEventResultModel[0], true);
            Assert.AreEqual("Bonfire", moved.Activity);
            Assert.AreEqual("", moved.TerrainEventId);
            Assert.AreEqual(0, moved.Joint.Count);
        }

        [TestMethod]
        public void OnlyTheGroupLeaderRoleInThatGroupChangesItsCalendar()
        {
            Profile P(string group, params string[] roles) => new Profile { group = new Group { id = group, roles = roles }, unit = new Unit { roles = new[] { "unit-member" } } };
            Assert.IsTrue(UserRoles.IsGroupLeader(new[] { P("g", "group-leader") }, "g"));
            Assert.IsFalse(UserRoles.IsGroupLeader(new[] { P("other", "group-leader"), P("g") }, "g"));
            Assert.IsFalse(UserRoles.IsGroupLeader(new[] { P("", "group-leader") }, ""));
            Assert.IsFalse(UserRoles.CanWriteUnit(P("g")));
        }
    }
}
