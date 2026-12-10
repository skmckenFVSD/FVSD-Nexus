using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanFmcsSamples
{
    internal static StudentPlanFmcsResponse Create()
    {
        var levels = new[] {
            new StudentPlanFmcsLevelOption(Guid.NewGuid(), "Developing", "The skill is developing with support.", "#EDF2F8", "#1F2430", 1),
            new StudentPlanFmcsLevelOption(Guid.NewGuid(), "Met", "The student demonstrates the skill.", "#9FB6C8", "#071940", 2)
        };
        (string Name, string[] Tasks)[] groups = [
            ("Comprehension", ["Self-correct as needed while reading", "Retell or sequence details from beginning, middle and end of story",
                "Locate story elements within text", "Identify main idea in a text", "Answer why and how questions to make simple inferences"]),
            ("Oral Language", ["Participates in daily shared reading", "Follows two-step oral directions in sequence", "Speaks in complete sentences",
                "Uses age-appropriate grammar, including correct past tense and plurals", "Groups words into logical categories", "Uses descriptive words to explain objects, actions or feelings", "Follows three-step oral directions in sequence"]),
            ("Phonemic Awareness", ["Recognize, identify and produce rhyming words", "Identify position of a phoneme in a word", "Segment and blend words with two or three phonemes",
                "Identify syllables in words", "Segment and blend words with four phonemes", "Segment and blend words with five phonemes"]),
            ("Phonics", ["Letters and letter sounds", "CVC short vowels", "Digraphs", "Two consonant blends", "Long vowel words with silent e",
                "Three consonant blends", "R-controlled vowels", "Vowel teams"]),
            ("Reading Fluency", ["Reads familiar words accurately", "Reads phrases smoothly", "Uses punctuation when reading", "Reads with expression", "Maintains meaning while reading"]),
            ("Writing & Conventions", ["Communicates ideas through writing", "Organizes ideas in sequence", "Uses spaces between words", "Writes complete sentences",
                "Uses capital letters", "Uses ending punctuation", "Reviews writing for meaning"])
        ];
        var goals = new List<StudentPlanFmcsGoal>();
        foreach (var group in groups)
        for (var i = 0; i < group.Tasks.Length; i++)
        {
            var initial = i == 0 ? levels[1] : levels[0];
            var current = i < 2 ? levels[1] : levels[0];
            var recorded = i < 3;
            goals.Add(new(Guid.NewGuid(), group.Tasks[i], $"INTERNAL-{goals.Count + 1:00}", "Literacy Continuum Progression", group.Name, $"Task {i + 1:00}", i + 1,
                Guid.NewGuid(), recorded ? initial.Id : null, recorded ? initial.Name : null, recorded ? initial.FillHex : null, recorded ? initial.FontHex : null,
                recorded ? new DateTimeOffset(2026, 9, 13, 0, 0, 0, TimeSpan.Zero) : null,
                recorded ? current.Id : null, recorded ? current.Name : null, recorded ? current.FillHex : null, recorded ? current.FontHex : null,
                recorded ? new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero) : null, null));
        }
        goals.Add(goals[0] with { Name = "Unsaved reference-only task", ProgressId = null });
        return new(Guid.NewGuid(), "2026 / 2027", StudentPlanFmcsPrintBlock.ModuleName,
            "Foundations supports foundational reading, writing and oral language. Progress reflects the student's growing independence in applying taught skills.", levels, goals);
    }
}
