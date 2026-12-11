using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

// Development-only synthetic data. No student or curriculum records are read.
internal static class StudentPlanGoalsPrintSamples
{
    internal static StudentPlanGoalsResponse Reference()
    {
        var sample = Create();
        var goal = sample.Goals[1];
        var objective = goal.Objectives[0];
        var knowledge = objective.AssignedKnowledge![0] with {
            Title = "Children explore how messages can be organized. (KUSP 01)",
            Knowledge = "<p>Messages can be shared for different reasons (purposes), including to learn and have fun.</p>"
                + "<p>Messages can be imaginary (fiction) or real (non-fiction).</p>"
                + "<p>Messages can be shared in a variety of forms, including</p><ul><li>stories</li><li>pictures</li><li>plays</li><li>land</li></ul>"
                + "<p>Messages, both real and imaginary, can follow a sequence (structure), including</p><ul><li>beginning</li><li>middle</li><li>ending</li></ul>"
                + "<p>Books and other forms of print are organized in specific ways (concepts of print):</p>"
                + "<ul><li>A book has a front and a back cover.</li><li>Words are made up of letters.</li><li>Print is read from left to right and top to bottom.</li>"
                + "<li>One print word represents one spoken word when read aloud.</li><li>Every word has a first and last letter.</li><li>Every sentence has a first and last word.</li></ul>",
            Understanding = "<p>Ideas and information can be organized in ways that support understanding messages.</p>",
            SkillsAndProcedures = "<p>Explore messages shared for different reasons.</p><p>Engage with messages for enjoyment.</p>"
                + "<p>Discuss the differences between messages that are imaginary (fiction) or real (non-fiction).</p>"
                + "<p>Explore messages shared in a variety of forms.</p><p>Discuss the beginning, middle, and ending in a message.</p>"
                + "<p>Identify the front and back of a book.</p><p>Identify where reading begins and where to go after (return sweep).</p>"
                + "<p>Identify the first and last letter in a word.</p><p>Identify the first and last word on a page or in a message.</p>"
                + "<p>Identify corresponding written words as they are read aloud.</p>"
        };
        return sample with { Goals = [goal with { Title = "Foundational literacy", Objectives = [objective with {
            Title = "Communicate and organize messages", AssignedKnowledge = [knowledge]
        }] }] };
    }
    internal static StudentPlanGoalsResponse Create(bool stress = false)
    {
        var outcome = new StudentPlanCurriculumItem(Guid.NewGuid(), "INTERNAL OUTCOME KEY", "Children explore how messages can be organized.", "", 1, Grade: 0);
        var nextOutcome = outcome with { Id = Guid.NewGuid(), Grade = 1, GradeLabel = "Grade 1", Title = "Students communicate ideas through familiar texts." };
        var knowledge = new StudentPlanCurriculumItem(Guid.NewGuid(), "INTERNAL KNOWLEDGE KEY", "Messages and organization", "", 1,
            Knowledge: "<p>Messages can be shared for different reasons, including to <strong>learn</strong> and have fun.</p><ul><li>Stories</li><li>Pictures</li><li>Plays</li></ul>",
            Understanding: "<p>Ideas and information can be organized in ways that support understanding messages.</p>",
            SkillsAndProcedures: "<p>Explore messages shared for different reasons.</p><p>Discuss the beginning, middle and ending in a message.</p>");
        if (stress) knowledge = knowledge with {
            Knowledge = string.Concat(Enumerable.Range(0, 80).Select(i => $"<p>KNOWLEDGE {i:000}: Preserve this complete curriculum evidence and its <strong>emphasis</strong> across pages.</p>")),
            Understanding = "<p>" + string.Concat(Enumerable.Range(0, 70).Select(i => $"UNDERSTANDING {i:000}: Information can be organized and shared in different ways. ")) + "</p>",
            SkillsAndProcedures = string.Concat(Enumerable.Range(0, 90).Select(i => $"<p>SKILL {i:000}: Communicate an idea, discuss the message and explain the sequence.</p>"))
        };
        StudentPlanObjective Objective(int order, int? progress) => new(Guid.NewGuid(), "INTERNAL OBJECTIVE RECORD", order, order,
            $"OBJECTIVE {order} EVIDENCE: The student will communicate an idea in a familiar reading or writing activity, using the agreed supports and success criteria.",
            "STRATEGY EVIDENCE: Model the task, provide guided practice, then gradually release support.", [10, 20], progress, "2026-11-27", null,
            knowledge.Id.ToString("D"), [knowledge]);
        var goal = new StudentPlanGoal(Guid.NewGuid(), "INTERNAL GOAL RECORD", 3, 1,
            "LONG TERM EVIDENCE: By June 4, 2027, the student will develop reading, writing and oral language skills, demonstrating growth in accuracy and communicating ideas through familiar activities.",
            "FAMILY EVIDENCE: Offer practical opportunities to read, write and talk together using activities shared by the teacher.",
            "2027-06-04", null, [Objective(3, 2), Objective(1, 3), Objective(2, 5)], Guid.NewGuid(), "Empower Reading",
            outcome.Id.ToString("D") + "|" + nextOutcome.Id.ToString("D"), [outcome, nextOutcome]);
        var second = goal with { Id = Guid.NewGuid(), AddedOrder = 1, SortOrder = 2,
            Description = "SECOND GOAL EVIDENCE: Communicate mathematical thinking through familiar materials and representations.",
            GoalDate = null, SectionName = "Mathematics", AssignedLearningOutcomes = [], LearningOutcomes = null,
            Objectives = [Objective(1, 2) with { AssignedKnowledge = [] }, Objective(2, 5) with { AssignedKnowledge = [] }]
        };
        if (stress) second = second with {
            Description = string.Concat(Enumerable.Range(0, 45).Select(i => $"LONG GOAL {i:000}: Retain this complete goal statement when it continues over a page boundary.\n")),
            Objectives = []
        };
        return new(Guid.NewGuid(), "synthetic", [second, goal], [],
            [new(10, "Teacher Observation"), new(20, "Weekly Testing")], true);
    }
}
