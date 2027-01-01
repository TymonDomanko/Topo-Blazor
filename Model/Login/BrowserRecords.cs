namespace Topo.Model.Login
{
    // Which of the things Topo keeps in the browser's local storage are about people, by their keys
    public static class BrowserRecords
    {
        // The award checks' findings, with Scouts' names. Topo works them out again, so they go whenever someone logs out.
        public const string AwardScanPrefix = "TopoAwardScan:";
        public const string YearsOfServiceScanPrefix = "TopoYosScan:";

        public static bool IsWorkedOut(string key) =>
            key.StartsWith(AwardScanPrefix, StringComparison.Ordinal) || key.StartsWith(YearsOfServiceScanPrefix, StringComparison.Ordinal);
    }
}
