using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using FVSDNexus.Api.Dataverse;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FVSDNexus.Api.Tests;

public sealed class StudentPlanExternalTeamTests
{
    private static readonly Guid Plan = Guid.NewGuid(), UserId = Guid.NewGuid(), MemberId = Guid.NewGuid();
    private static readonly StudentPlanExternalTeamUser User = new(UserId, "Directory Person", "teacher@school.test", "contact@school.test");
    private static readonly StudentPlanOralReadingFluencyOption[] Roles = [new(1, "Caseworker"), new(7, "Speech Language Pathologist")];
    private static StudentPlanExternalTeamResponse Team(bool linked = false) => new(Plan, "2026 / 2027", true,
        [new(MemberId, Plan, "IPP|existing@example.test", linked ? UserId : null, "Existing Person", "existing@example.test", "existing@example.test", 1, "Caseworker", "W/\"1\"")], [User], Roles);

    [Fact]
    public void User_lookup_includes_only_active_flagged_users_without_a_school_assignment_filter()
    {
        var query = DataverseAssessmentWorkspaceClient.ExternalTeamUsersQuery();
        Assert.Contains("statecode eq 0 and fvsd_externalteammember eq true", query);
        Assert.DoesNotContain("assignment", query); Assert.DoesNotContain("school", query);
        Assert.Contains("fvsd_powerappssignin", query); Assert.Contains("fullname", query);
        using var json = JsonDocument.Parse($$$"""
            {"value":[
              {"fvsd_userroleid":"{{{UserId}}}","statecode":0,"fvsd_externalteammember":true,"fvsd_powerappssignin":"USER@SCHOOL.TEST","fvsd_systemuser":{"fullname":"Eligible Person","internalemailaddress":"contact@school.test"}},
              {"fvsd_userroleid":"{{{Guid.NewGuid()}}}","statecode":0,"fvsd_externalteammember":false},
              {"fvsd_userroleid":"{{{Guid.NewGuid()}}}","statecode":1,"fvsd_externalteammember":true}
            ]}
            """);
        var user = Assert.Single(DataverseAssessmentWorkspaceClient.ParseExternalTeamUsers(json.RootElement));
        Assert.Equal("Eligible Person", user.FullName); Assert.Equal("user@school.test", user.UserPrincipalName);
        Assert.Equal("contact@school.test", user.EmailAddress);
    }

    [Fact]
    public void Members_are_scoped_to_the_ipp_preserve_manual_contacts_and_resolve_linked_users()
    {
        var query = DataverseAssessmentWorkspaceClient.ExternalTeamMembersQuery(Plan);
        Assert.Contains($"_fvsd_studentipp_value eq {Plan:D}", query); Assert.Contains("statecode eq 0", query);
        Assert.DoesNotContain("sortorder", query); Assert.DoesNotContain("addedorder", query);
        using var json = JsonDocument.Parse($$$"""
            {"value":[
              {"fvsd_studentippexternalteammemberid":"{{{MemberId}}}","_fvsd_studentipp_value":"{{{Plan}}}","statecode":0,"fvsd_fullname":"Manual Person","fvsd_emailaddress":"manual@outside.test","fvsd_externaluserrole":1,"@odata.etag":"W/\"1\""},
              {"fvsd_studentippexternalteammemberid":"{{{Guid.NewGuid()}}}","_fvsd_studentipp_value":"{{{Plan}}}","_fvsd_externaluser_value":"{{{UserId}}}","statecode":0,"fvsd_externaluser":{"fvsd_userroleid":"{{{UserId}}}","fvsd_powerappssignin":"user@school.test","fvsd_systemuser":{"fullname":"Linked Person"} } },
              {"fvsd_studentippexternalteammemberid":"{{{Guid.NewGuid()}}}","_fvsd_studentipp_value":"{{{Guid.NewGuid()}}}","statecode":0},
              {"fvsd_studentippexternalteammemberid":"{{{Guid.NewGuid()}}}","_fvsd_studentipp_value":"{{{Plan}}}","statecode":1}
            ]}
            """);
        var members = DataverseAssessmentWorkspaceClient.ParseExternalTeamMembers(Plan, json.RootElement);
        Assert.Equal(2, members.Count);
        Assert.Equal("Linked Person", members[0].FullName); Assert.Equal(UserId, members[0].ExternalUserId);
        Assert.Equal("user@school.test", members[0].EmailAddress);
        Assert.Equal("Manual Person", members[1].FullName); Assert.Null(members[1].ExternalUserId);
        Assert.Equal("manual@outside.test", members[1].EmailAddress); Assert.Equal("W/\"1\"", members[1].ETag);
    }

    [Fact]
    public void Manual_entries_require_name_email_and_role_and_generate_the_lowercase_name_on_every_save()
    {
        var input = new StudentPlanExternalTeamInput(null, " Manual Person ", "PERSON@EXTERNAL.TEST ", 1);
        var payload = DataverseAssessmentWorkspaceClient.ExternalTeamPayload("Student IPP", input, [User], Roles);
        Assert.Equal("Student IPP|person@external.test", payload["fvsd_name"]);
        Assert.Equal("Manual Person", payload["fvsd_fullname"]); Assert.Equal("person@external.test", payload["fvsd_emailaddress"]);
        Assert.Null(payload["fvsd_externaluser@odata.bind"]);
        var changed = DataverseAssessmentWorkspaceClient.ExternalTeamPayload("Student IPP", input with { EmailAddress = "changed@external.test" }, [], Roles);
        Assert.Equal("Student IPP|changed@external.test", changed["fvsd_name"]);
        foreach (var invalid in new[] { input with { FullName = " " }, input with { EmailAddress = " " }, input with { EmailAddress = "not-an-email" },
            input with { Role = null }, input with { Role = 99 }, input with { FullName = new string('a', 301) } })
            Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ExternalTeamPayload("IPP", invalid, [User], Roles));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ExternalTeamPayload(new string('a', 400), input, [], Roles));
    }

    [Fact]
    public void Linked_entries_take_the_trusted_user_UPN_and_clear_manual_fields_on_switch()
    {
        var payload = DataverseAssessmentWorkspaceClient.ExternalTeamPayload("IPP", new(UserId, "Spoofed name", "spoof@external.test", 7), [User], Roles);
        Assert.Equal("IPP|teacher@school.test", payload["fvsd_name"]);
        Assert.Equal($"/fvsd_userroles({UserId:D})", payload["fvsd_externaluser@odata.bind"]);
        Assert.Null(payload["fvsd_fullname"]); Assert.Null(payload["fvsd_emailaddress"]);
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ExternalTeamPayload("IPP", new(Guid.NewGuid(), "Name", "email@external.test", 1), [User], Roles));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ExternalTeamPayload("IPP", new(UserId, null, null, 1), [User with { UserPrincipalName = "" }], Roles));
        var existing = Team(linked: true).Members[0];
        var retained = DataverseAssessmentWorkspaceClient.ExternalTeamPayload("IPP", new(UserId, null, null, 1), [], Roles, existing);
        Assert.Equal("IPP|existing@example.test", retained["fvsd_name"]);
    }

    [Fact]
    public void Create_binds_only_the_selected_IPP_and_updates_cannot_reassign_the_parent_or_add_order_fields()
    {
        var team = Team(); var input = new StudentPlanExternalTeamInput(null, "Other Person", "other@external.test", 1);
        var create = Assert.Single(DataverseAssessmentWorkspaceClient.ExternalTeamWrites("IPP", team, new("create", input)));
        Assert.Equal(HttpMethod.Post, create.Method);
        Assert.Equal($"/fvsd_studentipps({Plan:D})", create.Payload["fvsd_studentipp@odata.bind"]);
        Assert.DoesNotContain("ownerid", create.Payload.Keys); Assert.DoesNotContain("fvsd_addedorder", create.Payload.Keys);
        var update = Assert.Single(DataverseAssessmentWorkspaceClient.ExternalTeamWrites("IPP", team, new("update", input, MemberId, "W/\"1\"")));
        Assert.Equal(HttpMethod.Patch, update.Method); Assert.Equal("W/\"1\"", update.ETag);
        Assert.Equal("IPP|other@external.test", update.Payload["fvsd_name"]);
        Assert.DoesNotContain("fvsd_studentipp@odata.bind", update.Payload.Keys);
    }

    [Fact]
    public void Remove_is_a_version_checked_inactivation_and_old_year_or_foreign_members_cannot_be_changed()
    {
        var team = Team(); var command = new StudentPlanExternalTeamChange("remove", Id: MemberId, ETag: "W/\"1\"");
        var remove = Assert.Single(DataverseAssessmentWorkspaceClient.ExternalTeamWrites("IPP", team, command));
        Assert.Equal(HttpMethod.Patch, remove.Method); Assert.Equal(1, remove.Payload["statecode"]); Assert.Equal(2, remove.Payload["statuscode"]);
        Assert.Equal(2, remove.Payload.Count);
        Assert.Throws<AssessmentWorkspaceConflictException>(() => DataverseAssessmentWorkspaceClient.ExternalTeamWrites("IPP", team, command with { ETag = "W/\"old\"" }));
        Assert.Throws<AssessmentWorkspaceAccessException>(() => DataverseAssessmentWorkspaceClient.ExternalTeamWrites("IPP", team, command with { Id = Guid.NewGuid() }));
        Assert.Throws<AssessmentWorkspaceAccessException>(() => DataverseAssessmentWorkspaceClient.ExternalTeamWrites("IPP", team with { CanEdit = false }, command));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ExternalTeamWrites("IPP", team, new("order")));
        Assert.Throws<ArgumentException>(() => DataverseAssessmentWorkspaceClient.ExternalTeamWrites("IPP", team,
            new("create", new(null, "Duplicate", "EXISTING@EXAMPLE.TEST", 1))));
    }

    [Theory]
    [InlineData(false, true, false, false, 401, 0)] [InlineData(false, true, false, true, 401, 0)]
    [InlineData(true, false, false, false, 403, 0)] [InlineData(true, false, false, true, 403, 0)]
    [InlineData(true, true, true, false, 403, 1)] [InlineData(true, true, true, true, 403, 1)]
    [InlineData(true, true, false, false, 200, 1)] [InlineData(true, true, false, true, 200, 1)]
    public async Task Endpoints_require_enabled_authenticated_access_and_preserve_the_exact_plan_scope(
        bool authenticated, bool enabled, bool denied, bool write, int status, int calls)
    {
        var assessments = DispatchProxy.Create<IDataverseAssessmentWorkspaceClient, TeamProxy>(); var proxy = (TeamProxy)(object)assessments; proxy.Deny = denied;
        using var factory = new DevelopmentRoleEndpointTests.RoleWebApplicationFactory().WithWebHostBuilder(builder => builder.ConfigureTestServices(services => {
            services.AddSingleton<IDataverseAccessContextClient>(new Access(enabled)); services.AddSingleton(assessments);
        }));
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(write ? HttpMethod.Post : HttpMethod.Get,
            $"/api/class-assignments/teacher-sections/{Teacher}/students/{Student}/plans/{Plan}/external-team" + (write ? "/changes" : ""));
        if (write) request.Content = JsonContent.Create(new StudentPlanExternalTeamChange("create", new(null, "Name", "name@outside.test", 1)));
        if (authenticated) request.Headers.Add("X-Test-Object-Id", "00000000-0000-0000-0000-000000000002");
        var response = await client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode); Assert.Equal(calls, proxy.Calls);
        if (status == 200) Assert.True(response.Headers.CacheControl?.NoStore);
    }
    private static readonly Guid Teacher = Guid.NewGuid(), Student = Guid.NewGuid();
    public class TeamProxy : DispatchProxy
    {
        public bool Deny; public int Calls;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Contains(method!.Name, new[] { nameof(IDataverseAssessmentWorkspaceClient.GetStudentPlanExternalTeamAsync), nameof(IDataverseAssessmentWorkspaceClient.ChangeStudentPlanExternalTeamAsync) });
            Assert.Equal(Teacher, args![3]); Assert.Equal(Student, args[4]); Assert.Equal(Plan, args[5]);
            Calls++; if (Deny) throw new AssessmentWorkspaceAccessException("Outside student scope.");
            return Task.FromResult(Team());
        }
    }
    private sealed class Access(bool enabled) : IDataverseAccessContextClient
    {
        public Task<DataverseAccessContext> GetAccessContextAsync(string email, Guid? entraObjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DataverseAccessContext(true, Guid.NewGuid(), null, email, entraObjectId, "Teacher", "Teacher", false, enabled, false, null, null));
    }
}
