using FVSDNexus.Api.Dataverse;

namespace FVSDNexus.Api.Documents;

// Used only by the Development-only local PDF layout diagnostic. No student data.
internal static class StudentPlanOpeningPageSamples
{
    internal static StudentPlanCodingResponse Coding()
    {
        var categories = new[] {
            new StudentPlanCodingCategoryOption(Guid.NewGuid(), "42", "Severe Emotional / Behavioural Disability"),
            new StudentPlanCodingCategoryOption(Guid.NewGuid(), "45", "Deafness"),
            new StudentPlanCodingCategoryOption(Guid.NewGuid(), "46", "Blindness"),
            new StudentPlanCodingCategoryOption(Guid.NewGuid(), "48", "Moderate Language Delay"),
            new StudentPlanCodingCategoryOption(Guid.NewGuid(), "56", "Visual Disability")
        };
        StudentPlanCodingGroup Group(int number) => new(number.ToString(), number == 0 ? "Primary SPED Coding" : $"Additional SPED Coding {number}",
            categories[number].Id, categories[number].Name, [$"Example condition {number + 1}", "Additional selected condition"],
            "<p>Support the student's <strong>participation and independence</strong> through planned classroom activities.</p>"
            + "<ul><li>Practise the agreed strategy in familiar activities.</li><li>Review progress with the student and family.</li></ul>"
            + "<p>Use observations from everyday learning to guide the next steps.</p>");
        return new(Guid.NewGuid(), "sample", Group(0), Enumerable.Range(1, 4).Select(Group).ToArray(), categories, [],
            ["Alternative Keyboard or Input Device", "Augmentative and Alternative Communication"], []);
    }

    public static StudentPlanOpeningPageModel Create(int signers)
    {
        var details = new StudentPlanDetails("2026 / 2027", "Grade 5", "Fort Vermilion School Division", "Foundations",
            "Demo Teacher", "Demo Principal", null, null, 85, null, null, new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero), true, false);
        var signatures = Enumerable.Range(1, signers).Select(order =>
        {
            var role = order == 1 ? "Teacher" : order == 2 ? "Principal" : "Parent / Guardian";
            var name = order == 1 ? "Demo Teacher" : order == 2 ? "Demo Principal" : $"Demo Family Member {order - 2}";
            return new StudentPlanSignature(Guid.NewGuid(), $"Demo | S{order:D2}", 1, "Needs to Sign", 1, role, name,
                "example@example.test", order, order, true, null, null, 0, "Open", 1, "Open", null);
        }).ToArray();
        return new(new("Student, Demo", "999999"), details, signatures, true, new DateTimeOffset(2026, 12, 10, 17, 0, 0, TimeSpan.Zero));
    }
}
