using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

internal static class StudentPlanLiteracySamples
{
    internal static StudentPlanEmpowerResponse Create(string sectionName)
    {
        string[] fills = ["#FFFFFF", "#E9EDF2", "#D2DCE4", "#B8C8D5", "#9FB6C8"];
        var levels = Enumerable.Range(0, 5).Select(number => new StudentPlanEmpowerLevelOption(Guid.NewGuid(),
            number == 0 ? "Not Evaluated" : $"Level {number}",
            number switch { 0 => "Use when the skill has not been introduced or there is not enough evidence.", 1 => "Considerable teacher support is needed.",
                2 => "Some teacher support is needed.", 3 => "Minimal teacher support is needed.", _ => "The skill is used independently and consistently." },
            fills[number], "#071940", number)).ToArray();
        StudentPlanEmpowerGoal Goal(int number, int foundation, string name, string description, bool saved = true) => new(
            Guid.NewGuid(), name, $"DEMO-FL{foundation}-{number:00}", description, $"Level {foundation}", "Grade 2 to 5",
            foundation == 1 ? "Decoding and Spelling" : "Comprehension and Vocabulary", number,
            saved ? Guid.NewGuid() : null, saved ? levels[1].Id : null, saved ? "Level 1" : null, saved ? fills[1] : null,
            saved ? "#071940" : null, saved ? new DateTimeOffset(2026, 9, 13, 0, 0, 0, TimeSpan.Zero) : null,
            saved ? levels[2].Id : null, saved ? "Level 2" : null, saved ? fills[2] : null, saved ? "#071940" : null,
            saved ? new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero) : null, null);
        var goals = new[] {
            Goal(1, 1, "Sounding Out Strategy", "Applies sound knowledge, blending and taught spelling rules to read and spell words."),
            Goal(2, 1, "Rhyming Strategy", "Uses rhyme recognition, spelling patterns and known words to read and spell related words."),
            Goal(3, 1, "Peeling Off Strategy", "Identifies and decodes word parts, including prefixes, suffixes and roots."),
            Goal(4, 1, "Metacognition: Strategy Review", "Names, describes and explains when and how to use taught decoding strategies."),
            Goal(5, 1, "Story Comprehension: Beginner", "Uses titles, pictures and story details to make predictions and sequence key events."),
            Goal(6, 1, "Vowel Alert Strategy", "Recognizes vowel sounds, cues and vowel combinations in words and connected text."),
            Goal(7, 1, "SPY Strategy", "Identifies known words within compound words and uses those parts to decode."),
            Goal(8, 1, "Metacognition: Game Plan", "Chooses, applies, monitors and adjusts strategies for unfamiliar words."),
            Goal(9, 2, "Activating the Word Web Strategy", "Activates prior knowledge through pictures, meanings and personal connections."),
            Goal(10, 2, "Reading Strategy: Predicting and Activating", "Makes logical predictions and uses knowledge and experience to support understanding."),
            Goal(11, 2, "Reading Strategy: Monitoring", "Checks understanding while reading and identifies when a strategy is needed."),
            Goal(12, 2, "Reading Strategy: Summarizing", "Identifies important ideas and communicates a summary of the text."),
            Goal(13, 2, "Reading Strategy: Clarifying", "Clarifies unfamiliar language and ideas using context, known strategies and discussion to support understanding."),
            Goal(14, 2, "Reading Strategy: Evaluating", "Evaluates meaning by asking questions about important events, characters and relationships in the text, and explains a response using relevant details."),
            Goal(15, 2, "Reading Strategy: Connecting", "Connects information from the text with prior knowledge and experience to explain ideas and support comprehension."),
            Goal(16, 2, "Reading Strategy: Sequencing", "Identifies and explains the sequence of important events and ideas, using taught strategies to make meaning and communicate a clear summary to others."),
            Goal(17, 2, "Reading Strategy: Reflecting", "Reflects on the strategies used before, during and after reading.\n\nExplains how these strategies supported understanding and identifies a useful next step for future reading."),
            Goal(18, 2, "Unassigned reference-only goal", "This reference has no saved IPP progress and must not print.", saved: false)
        };
        goals[0] = goals[0] with { InitialLevelName = "Initial-only rating", CurrentLevelName = "Current rating" };
        goals[4] = goals[4] with { InitialLevelId = null, InitialLevelName = null, InitialLevelFillHex = null, InitialLevelFontHex = null, InitialDate = null,
            CurrentLevelId = null, CurrentLevelName = null, CurrentLevelFillHex = null, CurrentLevelFontHex = null, CurrentDate = null };
        return new(Guid.NewGuid(), "2026 / 2027", sectionName,
            "Goals and progress reflect the student's learning within this program and growing independence in applying the taught strategies.", levels, goals);
    }
}
