using Topo.Model.BadgeOrder;
using Topo.Model.BadgeStore;
using Topo.Model.SectionReport;
using Topo.Model.UnitReport;

namespace TopoReportFunctionTest
{
    [TestClass]
    public class BadgeOrderTests
    {
        private static SectionReportModel Section(string section, Action<SectionBadges>? badges = null, int invested = 0)
        {
            var model = new SectionReportModel { Section = section, InvestedInPeriod = invested };
            badges?.Invoke(model.Badges);
            return model;
        }

        private static SectionReportSet Report(params SectionReportModel[] sections) => new SectionReportSet { Sections = sections.ToList() };

        private static UnitBadgeCount Count(string name, int count, string id = "") => new UnitBadgeCount { Name = name, Count = count, Id = id };

        [TestMethod]
        public void TheCatalogReadsEveryVariantAndFindsOneByProductAndOption()
        {
            Assert.IsTrue(ScoutShopCatalog.All.Count > 150);
            Assert.AreEqual(ScoutShopCatalog.All.Count, ScoutShopCatalog.All.Select(v => v.VariantId).Distinct().Count());
            var stage3 = ScoutShopCatalog.Find("oas-camping-badge", "Stage 3")!;
            Assert.AreEqual(43723152326749L, stage3.VariantId);
            Assert.AreEqual(1.2m, stage3.Price);
            Assert.IsNull(ScoutShopCatalog.Find("oas-camping-badge", "Stage 10"));
            Assert.IsNull(ScoutShopCatalog.Find("no-such-product", "Stage 1"));
        }

        [TestMethod]
        public void MilestonesAreTheProductOfTheirOwnSection()
        {
            var lines = BadgeOrderBuilder.Build(Report(Section("cub", b => b.Milestones.Add(Count("Milestone 2", 3))), Section("scout", b => b.Milestones.Add(Count("Milestone 2", 1)))));
            Assert.AreEqual(2, lines.Count);
            Assert.AreEqual(43723144757341L, lines.Single(l => l.Name == "Cub Milestone 2").Shop!.VariantId);
            Assert.AreEqual(43723145052253L, lines.Single(l => l.Name == "Scout Milestone 2").Shop!.VariantId);
            Assert.IsTrue(lines.All(l => l.Group == BadgeOrderBuilder.MilestonesGroup));
        }

        [TestMethod]
        public void AnOutdoorAdventureSkillStageIsOneLineAcrossSections()
        {
            var lines = BadgeOrderBuilder.Build(Report(
                Section("cub", b => b.OasStages.Add(new OasStageCount { Stream = "Camping", Stage = 3, Count = 1 })),
                Section("scout", b => b.OasStages.Add(new OasStageCount { Stream = "Camping", Stage = 3, Count = 2 }))));
            var line = lines.Single();
            Assert.AreEqual(3, line.Count);
            Assert.AreEqual("OAS Camping, Stage 3", line.Name);
            Assert.AreEqual(43723152326749L, line.Shop!.VariantId);
        }

        [TestMethod]
        public void SpecialInterestAreasMatchTheShopByNameForTheSection()
        {
            var lines = BadgeOrderBuilder.Build(Report(Section("scout", b =>
            {
                b.SiaCategories.Add(Count("Environment", 2));
                b.SiaCategories.Add(Count("Art & Literature", 1));
                b.SiaCategories.Add(Count("Creating a Better World", 1));
            })));
            Assert.AreEqual(43723178704989L, lines.Single(l => l.Name.EndsWith("Environment")).Shop!.VariantId);
            Assert.AreEqual(43723178672221L, lines.Single(l => l.Name.EndsWith("Art & Literature")).Shop!.VariantId);
            Assert.AreEqual(43723178639453L, lines.Single(l => l.Name.EndsWith("Creating a Better World")).Shop!.VariantId);
        }

        [TestMethod]
        public void YearsOfServiceUseTheServiceBadgeOfTheSection()
        {
            var lines = BadgeOrderBuilder.Build(Report(
                Section("scout", b => b.AdditionalAwards.Add(Count("Scout 3 Years of Service", 4, "yos_scout_3"))),
                Section("joey", b => b.AdditionalAwards.Add(Count("Joey 2 Years of Service", 1, "yos_joey_2"))),
                Section("rover", b => b.AdditionalAwards.Add(Count("Rover 1 Year of Service", 1, "yos_rover_1")))));
            Assert.AreEqual(43723173888093L, lines.Single(l => l.Name.StartsWith("Scout")).Shop!.VariantId);
            Assert.AreEqual(43723110645853L, lines.Single(l => l.Name.StartsWith("Joey")).Shop!.VariantId);
            Assert.AreEqual(43723166875741L, lines.Single(l => l.Name.StartsWith("Rover")).Shop!.VariantId);
            Assert.IsTrue(lines.All(l => l.Group == BadgeOrderBuilder.YearsOfServiceGroup));
        }

        [TestMethod]
        public void ACubCannotOrderAFourthYearBecauseTheShopHasNone()
        {
            var line = BadgeOrderBuilder.Build(Report(Section("cub", b => b.AdditionalAwards.Add(Count("Cub 4 Years of Service", 1, "yos_cub_4"))))).Single();
            Assert.IsFalse(line.InShop);
        }

        [TestMethod]
        public void CamperWalkaboutAndOtherAdditionalAwardsAreMatchedByTheirIds()
        {
            var lines = BadgeOrderBuilder.Build(Report(Section("scout", b =>
            {
                b.AdditionalAwards.Add(Count("Camper Award - 25 Nights", 2, "camper_award_25"));
                b.AdditionalAwards.Add(Count("Walkabout Award - 50km", 1, "walkabout_50"));
                b.AdditionalAwards.Add(Count("First Aid", 1, "first_aid"));
                b.AdditionalAwards.Add(Count("The Duke of Edinburgh's Award (Silver)", 1, "duke_of_edinburgh_silver"));
                b.AdditionalAwards.Add(Count("SES", 1, "ses"));
            })));
            Assert.AreEqual(43723086037085L, lines.Single(l => l.Name.StartsWith("Camper")).Shop!.VariantId);
            Assert.AreEqual(43723202461789L, lines.Single(l => l.Name.StartsWith("Walkabout")).Shop!.VariantId);
            Assert.AreEqual(43723099144285L, lines.Single(l => l.Name == "First Aid").Shop!.VariantId);
            Assert.AreEqual(43723096686685L, lines.Single(l => l.Name.Contains("Duke")).Shop!.VariantId);
            Assert.IsFalse(lines.Single(l => l.Name == "SES").InShop);
        }

        [TestMethod]
        public void IntroductionBadgesComeFromThoseInvestedInThePeriod()
        {
            var lines = BadgeOrderBuilder.Build(Report(Section("cub", invested: 5), Section("scout", invested: 0)));
            var line = lines.Single();
            Assert.AreEqual(5, line.Count);
            Assert.AreEqual(43723109466205L, line.Shop!.VariantId);
        }

        // What a new member is given when they join: the two the Scout Shop sells go in the cart, the rest are ordered by hand
        [TestMethod]
        public void NewMemberItemsAreListedAndOnlyTheShopsOnesGoInTheCart()
        {
            var items = new[]
            {
                Count("Group Tape", 3), Count("Scarf", 3), Count("Scarf Badge", 3), Count("Region Badge", 3),
                Count("Australian Scouting Badge", 2), Count("World Scouting Badge", 2)
            };
            var lines = BadgeOrderBuilder.Build(Report(
                Section("cub", b => b.InvestitureItems = items.ToList()),
                Section("scout", b => b.InvestitureItems = new List<UnitBadgeCount> { Count("Australian Scouting Badge", 1), Count("World Scouting Badge", 1) })));

            Assert.IsTrue(lines.All(l => l.Group == BadgeOrderBuilder.NewMemberGroup));
            Assert.AreEqual(3, lines.Single(l => l.Name == "Australian Scouting Badge").Count); // the same badge from two sections is one line
            Assert.AreEqual(43723074732125L, lines.Single(l => l.Name == "Australian Scouting Badge").Shop!.VariantId);
            Assert.AreEqual(43723205148765L, lines.Single(l => l.Name == "World Scouting Badge").Shop!.VariantId);
            CollectionAssert.AreEquivalent(new[] { "Group Tape", "Scarf", "Scarf Badge", "Region Badge" }, lines.Where(l => !l.InShop).Select(l => l.Name).ToList());
            StringAssert.Contains(BadgeOrderBuilder.CartLinks(lines).Single(), "43723205148765:3");
        }

        [TestMethod]
        public void PeakAwardsAreListedButNotMatchedToTheShop()
        {
            var line = BadgeOrderBuilder.Build(Report(Section("scout", b => b.PeakAwards = 2))).Single();
            Assert.AreEqual(BadgeOrderBuilder.PeakGroup, line.Group);
            Assert.AreEqual(2, line.Count);
            Assert.IsFalse(line.InShop);
        }

        [TestMethod]
        public void LinesAreInGroupOrderAndNothingAwardedMakesNoLines()
        {
            Assert.AreEqual(0, BadgeOrderBuilder.Build(Report(Section("scout"))).Count);
            var lines = BadgeOrderBuilder.Build(Report(Section("scout", b =>
            {
                b.PeakAwards = 1;
                b.Milestones.Add(Count("Milestone 1", 1));
                b.AdditionalAwards.Add(Count("Scout 1 Year of Service", 1, "yos_scout_1"));
                b.OasStages.Add(new OasStageCount { Stream = "Camping", Stage = 1, Count = 1 });
            })));
            CollectionAssert.AreEqual(
                new[] { BadgeOrderBuilder.YearsOfServiceGroup, BadgeOrderBuilder.MilestonesGroup, BadgeOrderBuilder.OasGroup, BadgeOrderBuilder.PeakGroup },
                lines.Select(l => l.Group).ToArray());
        }

        [TestMethod]
        public void TheCartLinkHasEachBadgeAndQuantityAndLeavesOutWhatTheShopDoesNotSell()
        {
            var lines = BadgeOrderBuilder.Build(Report(Section("scout", b =>
            {
                b.OasStages.Add(new OasStageCount { Stream = "Camping", Stage = 3, Count = 2 });
                b.AdditionalAwards.Add(Count("Scout 1 Year of Service", 8, "yos_scout_1"));
                b.AdditionalAwards.Add(Count("SES", 1, "ses"));
            })));
            var links = BadgeOrderBuilder.CartLinks(lines);
            Assert.AreEqual(1, links.Count);
            Assert.AreEqual("https://scoutshop.com.au/cart/43723173822557:8,43723152326749:2", links[0]);
        }

        [TestMethod]
        public void AnOrderOfAFewDozenLinesIsOneLinkAndALineWithNoneLeftIsNotInIt()
        {
            var lines = ScoutShopCatalog.All.Take(60).Select(v => new BadgeOrderLine { Group = "x", Name = v.Option, Count = 12, Shop = v }).ToList();
            lines[0].Count = 0;
            var links = BadgeOrderBuilder.CartLinks(lines);
            Assert.AreEqual(1, links.Count);
            Assert.IsTrue(links[0].Length < BadgeOrderBuilder.MostLinkLength);
            Assert.AreEqual(59, links[0].Substring("https://scoutshop.com.au/cart/".Length).Split(',').Length);
            Assert.IsFalse(links[0].Contains(lines[0].Shop!.VariantId.ToString() + ":"));
        }

        [TestMethod]
        public void AnOrderTooLongForOneLinkIsSplitAndNoBadgeIsLostOrRepeated()
        {
            var lines = ScoutShopCatalog.All.Take(120).Select(v => new BadgeOrderLine { Group = "x", Name = v.Option, Count = 3, Shop = v }).ToList();
            var links = BadgeOrderBuilder.CartLinks(lines);
            Assert.IsTrue(links.Count > 1);
            Assert.IsTrue(links.All(l => l.Length <= BadgeOrderBuilder.MostLinkLength));
            var entries = links.SelectMany(l => l.Substring("https://scoutshop.com.au/cart/".Length).Split(',')).ToList();
            CollectionAssert.AreEqual(lines.Select(l => $"{l.Shop!.VariantId}:3").ToList(), entries);
        }

        [TestMethod]
        public void TheCopiedListSaysWhatToOrderAndWhatIsNotInTheShop()
        {
            var lines = BadgeOrderBuilder.Build(Report(Section("scout", b =>
            {
                b.OasStages.Add(new OasStageCount { Stream = "Camping", Stage = 3, Count = 2 });
                b.AdditionalAwards.Add(Count("SES", 1, "ses"));
            })));
            // Outdoor Adventure Skills come before additional awards in the order
            Assert.AreEqual("2 x OAS Camping Badge: Stage 3\n1 x SES (not in the shop)\n", BadgeOrderBuilder.AsText(lines));
        }

        [TestMethod]
        public void EachUnitHasItsOwnLastOrderSoOneSectionsOrderDoesNotMoveTheOthers()
        {
            var contents = new BadgeStoreContents
            {
                Records =
                {
                    new BadgeStoreRecord { MemberId = "scout-unit", AwardId = "order_last", Awarded = new DateTime(2026, 8, 14) },
                    new BadgeStoreRecord { MemberId = "cub-unit", AwardId = "order_last", Awarded = new DateTime(2026, 5, 2) },
                    new BadgeStoreRecord { MemberId = "scout-unit", AwardId = "yos_start", Awarded = new DateTime(2026, 1, 25) }
                }
            };
            Assert.AreEqual(new DateTime(2026, 8, 14), BadgeOrderRecords.LastOrder(contents, "scout-unit"));
            Assert.AreEqual(new DateTime(2026, 5, 2), BadgeOrderRecords.LastOrder(contents, "cub-unit"));
            Assert.IsNull(BadgeOrderRecords.LastOrder(contents, "joey-unit"));
            var days = BadgeOrderRecords.LastOrders(contents, new[] { "joey-unit", "cub-unit", "scout-unit" });
            Assert.AreEqual(2, days.Count);
            Assert.IsFalse(days.ContainsKey("joey-unit"));
            Assert.IsNull(BadgeOrderRecords.LastOrder(new BadgeStoreContents(), "scout-unit"));
        }

        private static readonly DateTime Spring = new DateTime(2026, 9, 1);
        private static readonly DateTime Summer = new DateTime(2026, 11, 1);

        private static SectionReportModel Unit(string unitId, int camping3 = 0, int camping4 = 0, int peak = 0)
        {
            var model = Section("scout", b =>
            {
                if (camping3 > 0)
                {
                    b.OasStages.Add(new OasStageCount { Stream = "Camping", Stage = 3, Count = camping3 });
                }
                if (camping4 > 0)
                {
                    b.OasStages.Add(new OasStageCount { Stream = "Camping", Stage = 4, Count = camping4 });
                }
                b.PeakAwards = peak;
            });
            model.UnitId = unitId;
            return model;
        }

        private static Dictionary<string, DateTime> From(DateTime day, params string[] units) => units.ToDictionary(u => u, _ => day);

        private static Dictionary<string, Dictionary<string, DateTime>> Held(string unitId, string key, DateTime since) =>
            new Dictionary<string, Dictionary<string, DateTime>> { [unitId] = new Dictionary<string, DateTime> { [key] = since } };

        private static readonly Dictionary<string, Dictionary<string, DateTime>> NothingHeld = new Dictionary<string, Dictionary<string, DateTime>>();
        private const string Camping3 = "oas-camping-badge/Stage 3";

        [TestMethod]
        public void ABadgeLeftOutIsNotInTheCartOrTheCopiedList()
        {
            var lines = BadgeOrderBuilder.Build(Report(Unit("a", camping3: 2, camping4: 1)));
            lines.Single(l => l.Key == Camping3).LeftOut = true;
            var stage4 = ScoutShopCatalog.Find("oas-camping-badge", "Stage 4")!;
            Assert.AreEqual($"https://scoutshop.com.au/cart/{stage4.VariantId}:1", BadgeOrderBuilder.CartLinks(lines).Single());
            Assert.AreEqual("1 x OAS Camping Badge: Stage 4\n", BadgeOrderBuilder.AsText(lines));
        }

        [TestMethod]
        public void ALeftOutBadgeIsKeptForEachUnitThatWasAwardedItWithTheDayItWasCountedFrom()
        {
            var froms = new Dictionary<string, DateTime> { ["a"] = Spring, ["b"] = Summer, ["c"] = Summer };
            var lines = BadgeOrderBuilder.Build(Report(Unit("a", camping3: 2), Unit("b", camping3: 1), Unit("c", camping4: 1)), froms, NothingHeld, new EarlierFigures[0]);
            Assert.AreEqual(3, lines.Single(l => l.Key == Camping3).Count);
            lines.Single(l => l.Key == Camping3).LeftOut = true;
            Assert.AreEqual(Spring, BadgeOrderBuilder.HeldFor("a", lines)[Camping3]);
            Assert.AreEqual(Summer, BadgeOrderBuilder.HeldFor("b", lines)[Camping3]);
            Assert.AreEqual(0, BadgeOrderBuilder.HeldFor("c", lines).Count);
        }

        [TestMethod]
        public void ABadgeLeftOutEarlierIsCountedFromThatDayAndTheOthersFromTheLastOrder()
        {
            // Since the last order: one stage 3 and one stage 4. Since spring: three of each.
            var earlier = new EarlierFigures { UnitId = "a", From = Spring, Figures = Unit("a", camping3: 3, camping4: 3) };
            var lines = BadgeOrderBuilder.Build(Report(Unit("a", camping3: 1, camping4: 1)), From(Summer, "a"), Held("a", Camping3, Spring), new[] { earlier });
            var held = lines.Single(l => l.Key == Camping3);
            Assert.AreEqual(3, held.Count);
            Assert.AreEqual(Spring, held.HeldSince);
            var other = lines.Single(l => l.Key != Camping3);
            Assert.AreEqual(1, other.Count);
            Assert.IsNull(other.HeldSince);
            // Left out again, it keeps the first day; ordered, there is nothing to keep
            Assert.AreEqual(0, BadgeOrderBuilder.HeldFor("a", lines).Count);
            held.LeftOut = true;
            Assert.AreEqual(Spring, BadgeOrderBuilder.HeldFor("a", lines)[Camping3]);
        }

        [TestMethod]
        public void ABadgeLeftOutEarlierComesBackWithNothingNewAwarded()
        {
            var earlier = new EarlierFigures { UnitId = "a", From = Spring, Figures = Unit("a", camping3: 2) };
            var lines = BadgeOrderBuilder.Build(Report(Unit("a")), From(Summer, "a"), Held("a", Camping3, Spring), new[] { earlier });
            Assert.AreEqual(2, lines.Single().Count);
            Assert.AreEqual(Spring, lines.Single().HeldSince);
        }

        [TestMethod]
        public void ABadgeLeftOutEarlierStartsOutLeftOutAndOneTheShopDoesNotSellDoesToo()
        {
            var earlier = new EarlierFigures { UnitId = "a", From = Spring, Figures = Unit("a", camping3: 3) };
            var lines = BadgeOrderBuilder.Build(Report(Unit("a", camping3: 1, camping4: 1, peak: 1)), From(Summer, "a"), Held("a", Camping3, Spring), new[] { earlier });
            Assert.IsTrue(lines.Single(l => l.Key == Camping3).LeftOutByDefault);
            Assert.IsFalse(lines.Single(l => l.Key.StartsWith("oas-camping-badge/Stage 4")).LeftOutByDefault);
            Assert.IsTrue(lines.Single(l => !l.InShop).LeftOutByDefault);
        }

        [TestMethod]
        public void TakingTheLastOneOffLeavesTheBadgeOutWithItsQuantityAndPuttingItBackOrdersItAgain()
        {
            var line = BadgeOrderBuilder.Build(Report(Unit("a", camping3: 2))).Single();
            line.Change(-1);
            Assert.AreEqual(1, line.Count);
            Assert.IsFalse(line.LeftOut);
            line.Change(-1);
            Assert.AreEqual(1, line.Count);
            Assert.IsTrue(line.LeftOut);
            Assert.AreEqual(0, BadgeOrderBuilder.CartLinks(new[] { line }).Count);
            line.LeftOut = false;
            Assert.AreEqual(1, BadgeOrderBuilder.CartLinks(new[] { line }).Count);
        }

        [TestMethod]
        public void OnlyTheUnitThatLeftABadgeOutCountsItFromEarlier()
        {
            var earlier = new EarlierFigures { UnitId = "a", From = Spring, Figures = Unit("a", camping3: 5) };
            var lines = BadgeOrderBuilder.Build(Report(Unit("a", camping3: 1), Unit("b", camping3: 4)), From(Summer, "a", "b"), Held("a", Camping3, Spring), new[] { earlier });
            Assert.AreEqual(9, lines.Single().Count);
            Assert.AreEqual(Spring, lines.Single().CountedFrom["a"]);
            Assert.AreEqual(Summer, lines.Single().CountedFrom["b"]);
        }

        [TestMethod]
        public void OnlyDaysBeforeTheOneAUnitIsCountedFromAreReadAsEarlier()
        {
            var held = new Dictionary<string, Dictionary<string, DateTime>>
            {
                ["a"] = new Dictionary<string, DateTime> { ["x"] = Spring, ["y"] = Spring, ["z"] = Summer },
                ["not-chosen"] = new Dictionary<string, DateTime> { ["x"] = Spring }
            };
            var days = BadgeOrderRecords.EarlierDays(held, From(Summer, "a", "b"));
            CollectionAssert.AreEqual(new[] { Spring }, days["a"]);
            Assert.AreEqual(1, days.Count);
            Assert.AreEqual(0, BadgeOrderRecords.EarlierDays(held, From(Spring.AddDays(-1), "a")).Count);
        }

        private static EventComment Comment(string id, string text, int minute) =>
            new EventComment { id = id, text = text, created_datetime = Summer.AddMinutes(minute), member = new EventCommentMember { id = "leader" } };

        [TestMethod]
        public void TheLastOrderRecordCarriesTheLeftOutBadgesAndALaterOneReplacesThem()
        {
            var held = new Dictionary<string, DateTime> { [Camping3] = Spring, ["Additional awards/First \"Aid\""] = Summer };
            var first = Comment("1", BadgeStoreReader.AwardText("a", BadgeOrderRecords.LastOrderAwardId, Summer, null, held), 0);
            var contents = BadgeStoreReader.Resolve(new[] { first }, _ => true);
            var read = BadgeOrderRecords.Held(contents, new[] { "a", "b" });
            Assert.AreEqual(1, read.Count);
            CollectionAssert.AreEquivalent(held.ToList(), read["a"].ToList());
            Assert.AreEqual(Summer, BadgeOrderRecords.LastOrder(contents, "a"));

            var second = Comment("2", BadgeStoreReader.AwardText("a", BadgeOrderRecords.LastOrderAwardId, Summer.AddDays(7), null), 1);
            Assert.AreEqual(0, BadgeOrderRecords.Held(BadgeStoreReader.Resolve(new[] { first, second }, _ => true), new[] { "a" }).Count);

            var broken = Comment("3", "{\"v\":1,\"t\":\"award\",\"m\":\"a\",\"a\":\"order_last\",\"d\":\"2026-11-01\",\"h\":{\"x\":\"soon\"}}", 2);
            Assert.AreEqual(1, BadgeStoreReader.Resolve(new[] { broken }, _ => true).IgnoredUnreadable);
        }

        [TestMethod]
        public void MarkingAnOrderAgainTheSameDayIsWrittenWhenWhatWasLeftOutHasChanged()
        {
            var held = new Dictionary<string, DateTime> { [Camping3] = Spring };
            var contents = BadgeStoreReader.Resolve(new[] { Comment("1", BadgeStoreReader.AwardText("a", BadgeOrderRecords.LastOrderAwardId, Summer, null, held), 0) }, _ => true);
            Assert.IsTrue(BadgeStoreWrites.IsAlreadyRecorded(contents, "a", BadgeOrderRecords.LastOrderAwardId, Summer, null, held));
            Assert.IsFalse(BadgeStoreWrites.IsAlreadyRecorded(contents, "a", BadgeOrderRecords.LastOrderAwardId, Summer, null));
            var moved = new Dictionary<string, DateTime> { [Camping3] = Summer };
            Assert.IsFalse(BadgeStoreWrites.IsAlreadyRecorded(contents, "a", BadgeOrderRecords.LastOrderAwardId, Summer, null, moved));
        }

        [TestMethod]
        public void TheReportCountsCarryTheAwardIdForTheOrder()
        {
            var counts = AdditionalAwardCounts.Sorted(new Dictionary<string, int> { ["Scout 3 Years of Service"] = 2 }, new Dictionary<string, string> { ["Scout 3 Years of Service"] = "yos_scout_3" });
            Assert.AreEqual("yos_scout_3", counts.Single().Id);
        }
    }
}
