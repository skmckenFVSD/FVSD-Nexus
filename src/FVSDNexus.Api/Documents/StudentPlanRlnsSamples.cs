using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanRlnsSamples
{
    internal static StudentPlanEmpowerResponse Create()
    {
        StudentPlanEmpowerLevelOption[] levels = [
            new(Guid.NewGuid(), "Not Met", "The skill has not yet been demonstrated.", "#EDF2F8", "#1F2430", 1),
            new(Guid.NewGuid(), "Met", "The student demonstrates the skill.", "#9FB6C8", "#071940", 2)
        ];
        string[] tasks = ["Letter Sound Recognition (a /ă/ - at)", "Letter Formation", "Blend taught sounds", "Read a familiar word", "Write a familiar word", "Apply the taught pattern"];
        var goals = new List<StudentPlanEmpowerGoal>();
        foreach (var lesson in new[] { 1, 2, 10, 24 })
        {
            // Deliberately exercise an incomplete row, an extra row and a lesson
            // long enough to continue across pages. These are synthetic tasks.
            var count = lesson switch { 1 => 2, 2 => 7, 10 => 30, _ => 6 };
            for (var task = 1; task <= count; task++)
            {
                var recorded = task % 4 != 0;
                var current = recorded && task % 5 != 0;
                goals.Add(new(Guid.NewGuid(), $"{tasks[(task - 1) % tasks.Length]} [{lesson}.{task}]", $"RLNS-L{lesson}-{task:00}",
                    "Synthetic reference description", "Unspecified level", "All grades", $"Lesson {lesson}", lesson * 100 + task,
                    Guid.NewGuid(), recorded ? levels[0].Id : null, recorded ? levels[0].Name : null, recorded ? levels[0].FillHex : null, recorded ? levels[0].FontHex : null,
                    recorded ? new DateTimeOffset(2026, 9, 13, 0, 0, 0, TimeSpan.Zero) : null,
                    current ? levels[1].Id : null, current ? levels[1].Name : null, current ? levels[1].FillHex : null, current ? levels[1].FontHex : null,
                    current ? new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero) : null, null));
            }
        }
        goals.Add(goals[0] with { Name = "Unassigned reference-only task", ProgressId = null });
        return new(Guid.NewGuid(), "2026 / 2027", StudentPlanRlnsPrintBlock.ModuleName,
            "Lesson tasks support foundational literacy. Achievement reflects the student's progress with each assigned skill.", levels, goals);
    }
}
