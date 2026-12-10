using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanInterventionsSamples
{
    internal static StudentPlanInterventionsResponse Create()
    {
        StudentPlanIntervention Record(string name, int month, int day, string? interventionist, string teacher, string information,
            DateTimeOffset? withdrawn = null, string? reason = null) => new(Guid.NewGuid(), null, name, interventionist, teacher,
                "Demo School", "Grade 5", "English Language Arts and Literature", "DEMO", "Foundations",
                new DateTimeOffset(2026, month, day, 0, 0, 0, TimeSpan.Zero), withdrawn, reason, information, null);
        return new(Guid.NewGuid(), "2026 / 2027", [
            Record("Empower Decoding and Spelling", 9, 16, "Demo Interventionist", "Demo Teacher",
                "Practise agreed reading strategies during supported lessons.\n\nReview observations from classroom activities and discuss the next steps with the student and family."),
            Record("Earlier Reading Support", 9, 1, null, "Demo Support Teacher", "Retained information for the earlier support period.",
                new DateTimeOffset(2026, 11, 12, 0, 0, 0, TimeSpan.Zero), "Program completed"),
            Record("Multidisciplinary Team", 12, 1, "Demo Specialist", "Demo Teacher",
                "Coordinate classroom supports and review the student's participation.\nKeep the team's observations alongside the intervention record.")
        ]);
    }
}
