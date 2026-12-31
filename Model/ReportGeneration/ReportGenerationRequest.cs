namespace Topo.Model.ReportGeneration
{
    public enum ReportType
    {
        MemberList,
        PatrolList,
        PatrolSheets,
        SignInSheet,
        EventAttendance,
        Attendance,
        OASWorksheet,
        SIA,
        Milestone,
        Logbook,
        Wallchart,
        AdditionalAwards,
        Approvals,
        PersonalProgress,
        TermProgram,
        ProgramIdeas,
        ProposedActivities,
        ScoutingHistory,
        UnitReport,
        SectionReport,
        SiaProgress,
        ReadyToSubmit,
        AttendanceAnalysis,
        ProgramCalendar,
        // Added at the end: the type travels as a number, so the others must keep theirs
        OasSummary,
        MilestoneProgress
    }

    public enum OutputType
    {
        PDF,
        Excel
    }

    public class ReportGenerationRequest
    {
        public ReportType ReportType { get; set; } = ReportType.MemberList;
        public string GroupName { get; set; } = string.Empty;
        public string Section { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public string ReportData { get; set; } = string.Empty;
        public OutputType OutputType { get; set; } = OutputType.PDF;
        public bool IncludeLeaders { get; set; } = false;
        public string EventName { get; set; } = string.Empty;
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public TimeSpan CurrentUtcOffset { get; set; } = TimeZoneInfo.Local.GetUtcOffset(DateTime.Now);
        public bool BreakByPatrol { get; set; } = false;
        // Wallchart: leave out the nights camped and km hiked columns
        public bool HideLogbookTotals { get; set; } = false;
        public bool GroupByMember { get; set; } = false;
        public bool FormatLikeTerrain { get; set; } = false;
        public Topo.Model.Program.SignInSheetOptions SignInSheetOptions { get; set; } = new Topo.Model.Program.SignInSheetOptions();
    }
}
