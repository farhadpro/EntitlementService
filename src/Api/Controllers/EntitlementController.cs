using Application;
using Domain;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/entitlements")]
[Produces("application/json")]
public sealed class EntitlementController : ControllerBase
{
    private readonly IEntitlementService _service;
    private readonly ILogger<EntitlementController> _logger;

    public EntitlementController(IEntitlementService service, ILogger<EntitlementController> logger)
    {
        _service = service;
        _logger  = logger;
    }

    /// <summary>
    /// Evaluate whether a subject has a given permission on a resource.
    /// </summary>
    /// <remarks>
    /// Always returns HTTP 200. Read the <c>allowed</c> field to determine the decision.
    /// A 400 is returned only when the request body is malformed.
    ///
    /// **Sample — allow:**
    ///
    ///     POST /api/entitlements/check
    ///     { "subjectId": "cust-1", "permission": "VIEW_ACCOUNT", "resourceId": "acc-1" }
    ///
    /// **Sample — deny (wrong resource):**
    ///
    ///     POST /api/entitlements/check
    ///     { "subjectId": "cust-2", "permission": "VIEW_ACCOUNT", "resourceId": "acc-1" }
    /// </remarks>

    // TODO: subjectId should be extracted from the validated JWT claims
    // (e.g. HttpContext.User.FindFirst("sub")?.Value) rather than trusted from the request body. The caller's identity must be verified before the graph is queried.
    
    [HttpPost("check")]
    [ProducesResponseType(typeof(EntitlementCheckResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Check(
        [FromBody] EntitlementCheckRequest request,
        CancellationToken ct)
    {
        var result = await _service.CheckAsync(request, ct);
        return Ok(result);
    }
}
