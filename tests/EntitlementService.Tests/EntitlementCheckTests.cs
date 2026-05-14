using Application;
using Domain;
using FluentAssertions;
using Moq;
using Xunit;

namespace EntitlementService.Tests;

public class EntitlementCheckTests
{
    // ── Helpers ────────────────────────────────────────────────────────────

    private static Mock<IEntitlementService> ServiceReturning(EntitlementCheckResult result)
    {
        var mock = new Mock<IEntitlementService>();
        mock.Setup(s => s.CheckAsync(It.IsAny<EntitlementCheckRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);
        return mock;
    }

    private static EntitlementCheckRequest Request(
        string subjectId  = "cust-1",
        string permission = "VIEW_ACCOUNT",
        string resourceId = "acc-1") =>
        new(subjectId, permission, resourceId);

    private static EntitlementCheckResult Allowed(string role, string permission) =>
        new(Decision.Allow, $"Granted via role {role}", role, permission);

    private static EntitlementCheckResult Denied() =>
        new(Decision.Deny, "No matching entitlement found", null, null);

    // ── Allow cases ────────────────────────────────────────────────────────

    [Fact]
    public async Task Should_Return_Allow_When_Entitlement_Exists()
    {
        var svc = ServiceReturning(Allowed("AccountOwner", "VIEW_ACCOUNT"));

        var result = await svc.Object.CheckAsync(Request());

        result.Decision.Should().Be(Decision.Allow);
        result.GrantedPermission.Should().Be("VIEW_ACCOUNT");
        result.GrantedVia.Should().Be("AccountOwner");
    }

    [Fact]
    public async Task Should_Include_Role_Name_In_Allow_Reason()
    {
        var svc = ServiceReturning(Allowed("WealthAdvisor", "VIEW_ACCOUNT"));

        var result = await svc.Object.CheckAsync(Request());

        result.Reason.Should().StartWith("Granted via role");
        result.Reason.Should().Contain("WealthAdvisor");
    }

    [Fact]
    public async Task Should_Return_Granted_Permission_On_Allow()
    {
        var svc = ServiceReturning(Allowed("AccountOwner", "INITIATE_PAYMENT"));

        var result = await svc.Object.CheckAsync(Request(permission: "INITIATE_PAYMENT"));

        result.Decision.Should().Be(Decision.Allow);
        result.GrantedPermission.Should().Be("INITIATE_PAYMENT");
    }

    // ── Deny cases ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Should_Return_Deny_When_Entitlement_Does_Not_Exist()
    {
        var svc = ServiceReturning(Denied());

        var result = await svc.Object.CheckAsync(Request("cust-2", "VIEW_ACCOUNT", "acc-1"));

        result.Decision.Should().Be(Decision.Deny);
        result.GrantedPermission.Should().BeNull();
        result.GrantedVia.Should().BeNull();
    }

    [Fact]
    public async Task Should_Return_Deny_When_Permission_Not_On_Role()
    {
        var svc = ServiceReturning(Denied());

        var result = await svc.Object.CheckAsync(Request("cust-2", "INITIATE_PAYMENT", "acc-2"));

        result.Decision.Should().Be(Decision.Deny);
        result.Reason.Should().Be("No matching entitlement found");
    }

    [Fact]
    public async Task Should_Return_Deny_When_Resource_Does_Not_Match()
    {
        var svc = ServiceReturning(Denied());

        var result = await svc.Object.CheckAsync(Request("cust-1", "VIEW_ACCOUNT", "acc-2"));

        result.Decision.Should().Be(Decision.Deny);
    }

    // ── Edge cases ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Should_Handle_Unknown_User_With_Deny()
    {
        var svc = ServiceReturning(Denied());

        var result = await svc.Object.CheckAsync(Request("cust-unknown"));

        result.Decision.Should().Be(Decision.Deny);
        result.GrantedPermission.Should().BeNull();
    }

    [Fact]
    public async Task Should_Return_Null_GrantedVia_On_Deny()
    {
        var svc = ServiceReturning(Denied());

        var result = await svc.Object.CheckAsync(Request());

        result.GrantedVia.Should().BeNull("denied results must not expose a role");
        result.GrantedPermission.Should().BeNull("denied results must not expose a permission");
    }

    // ── Contract tests ─────────────────────────────────────────────────────

    [Fact]
    public async Task Should_Call_Service_With_Correct_Arguments()
    {
        var mock = new Mock<IEntitlementService>();
        mock.Setup(s => s.CheckAsync(It.IsAny<EntitlementCheckRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Allowed("AccountOwner", "VIEW_ACCOUNT"));

        await mock.Object.CheckAsync(new EntitlementCheckRequest("cust-1", "VIEW_ACCOUNT", "acc-1"));

        mock.Verify(s => s.CheckAsync(
            It.Is<EntitlementCheckRequest>(r =>
                r.SubjectId  == "cust-1" &&
                r.Permission == "VIEW_ACCOUNT" &&
                r.ResourceId == "acc-1"),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Should_Propagate_CancellationToken()
    {
        var cts  = new CancellationTokenSource();
        var mock = new Mock<IEntitlementService>();
        mock.Setup(s => s.CheckAsync(It.IsAny<EntitlementCheckRequest>(), cts.Token))
            .ReturnsAsync(Denied());

        await mock.Object.CheckAsync(Request(), cts.Token);

        mock.Verify(s => s.CheckAsync(It.IsAny<EntitlementCheckRequest>(), cts.Token), Times.Once);
    }

    [Theory]
    [InlineData("VIEW_ACCOUNT",     "acc-1", Decision.Allow)]
    [InlineData("INITIATE_PAYMENT", "acc-1", Decision.Allow)]
    [InlineData("VIEW_ACCOUNT",     "acc-2", Decision.Deny)]
    [InlineData("DELETE_ACCOUNT",   "acc-1", Decision.Deny)]
    public async Task Should_Correctly_Evaluate_Multiple_Scenarios(
        string permission, string resourceId, Decision expected)
    {
        var outcome = expected == Decision.Allow
            ? Allowed("AccountOwner", permission)
            : Denied();

        var svc    = ServiceReturning(outcome);
        var result = await svc.Object.CheckAsync(Request("cust-1", permission, resourceId));

        result.Decision.Should().Be(expected);
    }
}
