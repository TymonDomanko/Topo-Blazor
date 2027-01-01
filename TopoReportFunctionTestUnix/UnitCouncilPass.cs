using Topo.Model.Login;
using Topo.Model.ProgramBuilder;

namespace TopoReportFunctionTest
{
    // Putting the leader on a unit council for a push and taking them off again, with a made-up Terrain
    [TestClass]
    public class UnitCouncilPassTests
    {
        private readonly Dictionary<string, bool> _council = new Dictionary<string, bool> { ["scouts"] = true, ["cubs"] = false, ["joeys"] = false };
        private readonly List<string> _writes = new List<string>();
        private List<CouncilStay> _kept = new List<CouncilStay>();
        private Func<string, bool, int> _answer = (_, _) => 204;
        private bool _readable = true;

        private UnitCouncilPass Pass() => new UnitCouncilPass(
            _ => Task.FromResult<IEnumerable<MemberUnit>?>(_readable ? _council.Select(c => new MemberUnit { id = c.Key, duty = "adult_leader", unit_council = c.Value }).ToList() : null),
            (stay, on) =>
            {
                Assert.IsTrue(!on || _kept.Any(k => k.UnitId == stay.UnitId), "noted before it is done");
                _writes.Add($"{stay.UnitId} {stay.Duty} {on}");
                var status = _answer(stay.UnitId, on);
                if (status == 204)
                {
                    _council[stay.UnitId] = on;
                }
                return Task.FromResult(new TerrainWriteResult { StatusCode = status });
            },
            () => Task.FromResult(_kept.ToList()), stays => { _kept = stays; return Task.CompletedTask; }, () => Task.CompletedTask);

        private static CouncilUnit[] Units(params string[] ids) => ids.Select(i => new CouncilUnit { UnitId = i, UnitName = i, GroupId = "g" }).ToArray();
        private static CouncilVisit Visit() => new CouncilVisit { MemberId = "me" };
        private static CouncilStay Stay(string unit, string member = "me") => new CouncilStay { MemberId = member, UnitId = unit, UnitName = unit, GroupId = "g", Duty = "adult_leader", SinceUtc = new DateTime(2026, 1, 1) };

        [TestMethod]
        public async Task OnlyTheCouncilsTheLeaderIsNotOnAreJoinedAndLeft()
        {
            var visit = Visit();
            await Pass().Begin(visit, Units("scouts", "cubs"));
            Assert.IsTrue(_council["cubs"]);
            await Pass().End(visit);
            CollectionAssert.AreEqual(new[] { "cubs adult_leader True", "cubs adult_leader False" }, _writes);
            Assert.IsTrue(_council["scouts"]);
            Assert.AreEqual(0, _kept.Count);
            Assert.AreEqual("", visit.Warning);
        }

        [TestMethod]
        public async Task ARefusedJoinIsExplainedAndNothingIsLeft()
        {
            _answer = (_, _) => 403;
            var visit = Visit();
            await Pass().Begin(visit, Units("cubs"));
            var sends = 0;
            var answer = await Pass().Send(visit, "cubs", () => { sends++; return Task.FromResult(new TerrainWriteResult { StatusCode = 403 }); });
            await Pass().End(visit);
            Assert.AreEqual(1, sends);
            StringAssert.Contains(answer.Message, "not on cubs's Unit Council");
            Assert.AreEqual(1, _writes.Count);
            Assert.AreEqual(0, _kept.Count);
        }

        [TestMethod]
        public async Task ARefusalJustAfterJoiningIsTriedAgainButOtherFailuresAreNot()
        {
            var visit = Visit();
            await Pass().Begin(visit, Units("scouts", "cubs"));
            var sends = 0;
            Assert.IsTrue((await Pass().Send(visit, "cubs", () => Task.FromResult(new TerrainWriteResult { StatusCode = ++sends < 3 ? 403 : 204 }))).Success);
            sends = 0;
            await Pass().Send(visit, "cubs", () => { sends++; return Task.FromResult(new TerrainWriteResult { StatusCode = 0 }); });
            Assert.AreEqual(1, sends, "it may have been taken, and would be added twice");
            sends = 0;
            await Pass().Send(visit, "scouts", () => { sends++; return Task.FromResult(new TerrainWriteResult { StatusCode = 403 }); });
            Assert.AreEqual(1, sends);
        }

        [TestMethod]
        public async Task NotBeingTakenOffIsSaidAndRememberedAndDoesNotStopTheOthers()
        {
            _answer = (unit, on) => !on && unit == "cubs" ? 500 : 204;
            var visit = Visit();
            await Pass().Begin(visit, Units("cubs", "joeys"));
            await Pass().End(visit);
            StringAssert.Contains(visit.Warning, "cubs");
            Assert.IsFalse(_council["joeys"]);
            Assert.AreEqual("cubs", _kept.Single().UnitId);

            _answer = (_, _) => 204;
            var later = Visit();
            await Pass().End(later);
            Assert.IsFalse(_council["cubs"]);
            Assert.AreEqual(0, _kept.Count);
        }

        [TestMethod]
        public async Task AJoinWithNoAnswerIsUndoneAnyway()
        {
            _answer = (_, on) => on ? 0 : 204;
            var visit = Visit();
            await Pass().Begin(visit, Units("cubs"));
            await Pass().End(visit);
            Assert.AreEqual("cubs adult_leader False", _writes.Last());
            Assert.AreEqual("", visit.Note);
        }

        [TestMethod]
        public async Task OneLeftBehindIsOnlyWrittenWhereItIsStillSo()
        {
            _council["cubs"] = true;
            // off already, in a unit they have left, and someone else's who uses this browser
            _kept = new List<CouncilStay> { Stay("cubs"), Stay("joeys"), Stay("gone"), Stay("cubs", "other") };
            await Pass().End(Visit());
            CollectionAssert.AreEqual(new[] { "cubs adult_leader False" }, _writes);
            Assert.AreEqual("other", _kept.Single().MemberId);
        }

        [TestMethod]
        public async Task ARecentOneIsLeftForTheTabThatIsUsingIt()
        {
            Assert.IsNull(await Pass().LeftBehindIn("me", DateTime.UtcNow));
            _kept.Add(Stay("cubs"));
            Assert.AreEqual(TimeSpan.FromMinutes(4), await Pass().LeftBehindIn("me", _kept[0].SinceUtc.AddMinutes(1)));
            Assert.AreEqual(TimeSpan.Zero, await Pass().LeftBehindIn("me", _kept[0].SinceUtc.AddHours(1)));
        }

        [TestMethod]
        public async Task NothingIsWrittenWhenTheLeadersUnitsCouldNotBeRead()
        {
            _readable = false;
            var visit = Visit();
            await Pass().Begin(visit, Units("cubs"));
            await Pass().End(visit);
            Assert.AreEqual(0, _writes.Count);
        }

        [TestMethod]
        public void ARefusalSaysWhatTerrainSaid()
        {
            StringAssert.Contains(new TerrainWriteResult { StatusCode = 403, Body = "{\"message\":\"Not a council member.\"}" }.Message, "refused it: Not a council member");
            StringAssert.Contains(new TerrainWriteResult { StatusCode = 403, Body = "<html>" }.Message, "may not have permission");
            StringAssert.Contains(new TerrainWriteResult { StatusCode = 403, Body = "[]" }.Message, "may not have permission");
        }
    }
}
