using Topo.Model.Common;

namespace TopoReportFunctionTest
{
    [TestClass]
    public class TerrainReadExceptionTests
    {
        [TestMethod]
        [DataRow("{\"results\":[]}", true)]
        [DataRow("{\"message\":\"Internal server error\"}", false)]
        [DataRow("", false)]
        public void AnErrorIsNotAnEmptyList(string body, bool expected) => Assert.AreEqual(expected, TerrainReadException.IsList(body));

        [TestMethod]
        public void OnlyAForbiddenReadIsRefused()
        {
            Assert.IsTrue(new TerrainReadException("the members", 403).Refused);
            Assert.IsFalse(new TerrainReadException("the members", 500).Refused);
            Assert.IsFalse(new TerrainReadException("the members", 0).Refused);
            Assert.AreEqual("Couldn't read the members from Terrain.", new TerrainReadException("the members", 0).Message);
        }
    }
}
