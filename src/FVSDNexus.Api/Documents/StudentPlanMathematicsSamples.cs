using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanMathematicsSamples
{
    internal static StudentPlanMathematicsResponse Create()
    {
        var levels = new[] {
            new StudentPlanMathematicsLevelOption(Guid.NewGuid(), "Not Met", "The skill has not yet been demonstrated.", "#EDF2F8", "#173B56", 1),
            new StudentPlanMathematicsLevelOption(Guid.NewGuid(), "In Progress", "The skill is developing with support.", "#D2DCE4", "#173B56", 2),
            new StudentPlanMathematicsLevelOption(Guid.NewGuid(), "Met", "The student demonstrates the skill independently.", "#9FB6C8", "#071940", 3)
        };
        (string Outcome, string Grade, string Description, string[] Tasks)[] sets = [
            ("Number Outcome 1", "Kindergarten", "Quantity to 10", ["Noticing Quantity", "Representing Quantity", "Counting Principles", "Recognizing Quantity Efficiently",
                "Comparing Quantity", "Composing Quantity", "Operating in Familiar Situations", "Outcome Expectation"]),
            ("Number Outcome 1", "Grade 1", "Quantity to 100", ["Kindergarten Foundations", "Representing Quantities to 100", "Counting Sequences within 100",
                "Structuring Quantities as Tens and Ones", "Conserving and Renaming Equivalent Quantities", "Comparing, Ordering, and Relating Quantities", "Outcome Expectation"]),
            ("Number Outcome 2", "Kindergarten", "Composing Quantities within 10", ["Counting, Representing, and Comparing Quantities within 10", "Recognizing Parts and Wholes",
                "Composing Quantities within 5", "Composing Quantities within 10", "Decomposing Quantities", "Explaining Quantity Relationships", "Outcome Expectation"])
        ];
        var goals = new List<StudentPlanMathematicsGoal>();
        foreach (var set in sets)
        for (var index = 0; index < set.Tasks.Length; index++)
        {
            var recorded = index < 3;
            goals.Add(new(Guid.NewGuid(), set.Tasks[index], $"INTERNAL-MATH-{goals.Count + 1:00}", set.Description,
                set.Outcome, set.Grade, index == 0 ? "Precursor" : $"Level {index:00}", index, Guid.NewGuid(),
                recorded ? levels[0].Id : null, recorded ? "Initial-only result" : null, recorded ? levels[0].FillHex : null, recorded ? levels[0].FontHex : null,
                recorded ? new DateTimeOffset(2026, 9, 13, 0, 0, 0, TimeSpan.Zero) : null,
                recorded ? levels[1].Id : null, recorded ? "Current result" : null, recorded ? levels[1].FillHex : null, recorded ? levels[1].FontHex : null,
                recorded ? new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero) : null, null));
        }
        goals.Add(goals[0] with { GoalId = Guid.NewGuid(), Name = "Unassigned reference-only task", ProgressId = null });
        return new(Guid.NewGuid(), "2026 / 2027", "Mathematics",
            "This section reports progress through the mathematics learning progression. Results reflect growing understanding and independence in applying mathematical skills.", levels, goals);
    }
}
