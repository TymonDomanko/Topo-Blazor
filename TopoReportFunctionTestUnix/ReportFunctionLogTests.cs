using Newtonsoft.Json;
using Topo.Model.ReportGeneration;

namespace TopoReportFunctionTest
{
    [TestClass]
    public class ReportFunctionLogTests
    {
        [TestMethod]
        [DoNotParallelize]
        [DataRow("[{\"first_name\":\"Zebedee\"}]")]
        // a report that fails: the error's message quotes what could not be read
        [DataRow("[{\"isAdultLeader\":\"Zebedee\"}]")]
        public void TheReportFunctionLogsNothingAboutMembers(string members)
        {
            SetEnvironment.SetSyncfusionLicense();
            var request = new ReportGenerationRequest { ReportType = ReportType.MemberList, OutputType = OutputType.Excel, GroupName = "Zebedee's group", Section = "scout", UnitName = "Unit", ReportData = members };
            var log = new StringWriter();
            var console = Console.Out;
            Console.SetOut(log);
            try
            {
                new TopoReportFunction.Function().FunctionHandler(new Amazon.Lambda.APIGatewayEvents.APIGatewayProxyRequest { Body = JsonConvert.SerializeObject(request) }, null!);
            }
            finally
            {
                Console.SetOut(console);
            }

            StringAssert.Contains(log.ToString(), "Report: MemberList as Excel");
            Assert.IsFalse(log.ToString().Contains("Zebedee"));
        }
    }
}
