using System.Security.Claims;

namespace FVSDNexus.Api.Dataverse;

internal static class PlanComposerPreferencesEndpoints
{
    internal static void MapPlanComposerPreferences(this WebApplication app)
    {
        var group = app.MapGroup("/api/me/plan-composer-preferences").RequireAuthorization();
        group.MapGet("", (HttpContext context, IDataverseAccessContextClient access,
            IPlanComposerPreferencesClient preferences, CancellationToken cancellationToken) =>
            HandleAsync(context, access, preferences, null, cancellationToken));
        group.MapPut("", (HttpContext context, IDataverseAccessContextClient access,
            IPlanComposerPreferencesClient preferences, PlanComposerPreferences command, CancellationToken cancellationToken) =>
            HandleAsync(context, access, preferences, command, cancellationToken));
    }

    private static async Task<IResult> HandleAsync(HttpContext context, IDataverseAccessContextClient access,
        IPlanComposerPreferencesClient preferences, PlanComposerPreferences? command, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        // Preferences belong to the real signed-in user, including when a
        // developer is previewing another user's assignments.
        var email = context.User.FindFirst("preferred_username")?.Value
            ?? context.User.FindFirst("email")?.Value ?? context.User.FindFirst(ClaimTypes.Email)?.Value;
        if (string.IsNullOrWhiteSpace(email))
            return Results.Problem(title: "The signed-in account does not contain an email address.", statusCode: 400);
        var objectId = Guid.TryParse(context.User.FindFirst("oid")?.Value, out var id) ? id : (Guid?)null;
        var user = await access.GetAccessContextAsync(email, objectId, cancellationToken);
        if (!user.RoleRecordFound || !user.PocEnabled || user.EffectiveRole == "No Access" || user.UserRoleId is not Guid userRoleId)
            return Results.Problem(title: "The signed-in user is not enabled to save Nexus preferences.", statusCode: 403);
        try
        {
            if (command is null) return Results.Ok(new { preferences = await preferences.ReadAsync(userRoleId, cancellationToken) });
            command.Validate();
            await preferences.SaveAsync(userRoleId, command, cancellationToken);
            return Results.NoContent();
        }
        catch (ArgumentException exception)
        {
            return Results.Problem(title: exception.Message, statusCode: 400);
        }
        catch (AssessmentWorkspaceConflictException exception)
        {
            return Results.Problem(title: exception.Message, statusCode: 409);
        }
        catch (HttpRequestException exception)
        {
            return Results.Problem(title: exception.StatusCode == System.Net.HttpStatusCode.Forbidden
                ? "Your account does not have permission to read or update its Nexus configuration."
                : "Nexus preferences could not be reached. Please try again.",
                statusCode: exception.StatusCode == System.Net.HttpStatusCode.Forbidden ? 403 : 502);
        }
    }
}
