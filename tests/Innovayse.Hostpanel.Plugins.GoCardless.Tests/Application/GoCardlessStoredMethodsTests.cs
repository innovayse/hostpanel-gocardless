using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Application;

/// <summary>
/// The stored methods of a client, which at GoCardless are Direct Debit mandates: the customer, a save session on the
/// hosted pages, listing, the default and removal, and that a method is only ever touched for its own customer.
/// </summary>
public sealed class GoCardlessStoredMethodsTests
{
    /// <summary>The address the payer returns to after saving a method.</summary>
    private const string ReturnUrl = "https://shop.example.test/methods";

    /// <summary>Sets up the two reads that turn a mandate into a stored method.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="mandateStatus">The status word of the mandate.</param>
    private static void GivenAMandate(GatewayHarness harness, string mandateStatus = "active")
    {
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.MandatePath, HttpStatusCode.OK, GoCardlessSamples.Mandate(mandateStatus));
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.BankAccountsPath, HttpStatusCode.OK, GoCardlessSamples.BankAccountList());
    }

    /// <summary>Sets up the billing request of a save session.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="status">The billing request status word.</param>
    /// <param name="mandateId">The mandate the billing request created, or <see langword="null"/> for none.</param>
    private static void GivenASession(GatewayHarness harness, string status, string? mandateId)
    {
        var billingRequest = GoCardlessSamples.BillingRequest(status, null, mandateId: mandateId);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, billingRequest);
    }

    /// <summary>The customer is created with the host's reference and e-mail address, under a key of the reference.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task EnsureCustomerAsync_NewClient_CreatesTheCustomerUnderTheClientKey()
    {
        using var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post, GoCardlessSamples.CustomersPath, HttpStatusCode.Created, GoCardlessSamples.Customer());

        var result = await harness.Gateway.EnsureCustomerAsync(
            new CredentialCustomerContext("client-1", "payer@example.test", "Pat Payer"), CancellationToken.None);

        Assert.Equal(GoCardlessSamples.CustomerId, result.CustomerRef);
        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal(GoCardlessRequestIds.ForCustomer("client-1"), request.Headers["Idempotency-Key"]);
        var customer = JsonDocument.Parse(request.Body).RootElement.GetProperty("customers");
        Assert.Equal("payer@example.test", customer.GetProperty("email").GetString());
        Assert.Equal("client-1", customer.GetProperty("metadata").GetProperty("clientReference").GetString());
        Assert.DoesNotContain("Pat Payer", request.Body, StringComparison.Ordinal);
        Assert.DoesNotContain(
            harness.Logger.Entries, entry => entry.Message.Contains("payer@example.test", StringComparison.Ordinal));
    }

    /// <summary>A client without an e-mail address is created without one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task EnsureCustomerAsync_NoEmail_LeavesItOut()
    {
        using var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post, GoCardlessSamples.CustomersPath, HttpStatusCode.Created, GoCardlessSamples.Customer());

        await harness.Gateway.EnsureCustomerAsync(
            new CredentialCustomerContext("client-1", null, null), CancellationToken.None);

        Assert.Equal(
            "{\"customers\":{\"metadata\":{\"clientReference\":\"client-1\"}}}",
            Assert.Single(harness.Handler.Requests).Body);
    }

    /// <summary>Asking again for the same client meets the first customer, which GoCardless names in its conflict.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task EnsureCustomerAsync_RepeatedClient_AnswersTheCustomerOfTheConflict()
    {
        using var harness = new GatewayHarness();
        var conflict = GoCardlessSamples.Error(
            "invalid_api_usage", "idempotent_creation_conflict", GoCardlessSamples.CustomerId);
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.CustomersPath, HttpStatusCode.Conflict, conflict);

        var result = await harness.Gateway.EnsureCustomerAsync(
            new CredentialCustomerContext("client-1", null, null), CancellationToken.None);

        Assert.Equal(GoCardlessSamples.CustomerId, result.CustomerRef);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A save session is a mandate-only billing request and a hosted page flow that sends the payer back.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task BeginSaveMethodAsync_ValidContext_OpensAMandateOnlyHostedPage()
    {
        using var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.BillingRequestsPath,
            HttpStatusCode.Created,
            GoCardlessSamples.BillingRequest("pending", null));
        harness.Handler.Reply(
            HttpMethod.Post, GoCardlessSamples.FlowsPath, HttpStatusCode.Created, GoCardlessSamples.Flow());

        var session = await harness.Gateway.BeginSaveMethodAsync(
            new SaveMethodContext(GoCardlessSamples.CustomerId, ReturnUrl), CancellationToken.None);

        Assert.Equal(GoCardlessSamples.BillingRequestId, session.SessionId);
        Assert.Equal(SaveMethodMode.Redirect, session.Mode);
        Assert.Equal(GoCardlessSamples.SandboxHostedPage, session.RedirectUrl);
        Assert.Null(session.ClientToken);
        var created = harness.Handler.Requests.First(r => r.Path == GoCardlessSamples.BillingRequestsPath);
        Assert.Equal(
            "{\"billing_requests\":{\"mandate_request\":{\"currency\":\"EUR\"},"
            + "\"links\":{\"customer\":\"CU0000SYNTHETIC1\"}}}",
            created.Body);
        Assert.False(created.Headers.ContainsKey("Idempotency-Key"));
        var flow = harness.Handler.Requests.First(r => r.Path == GoCardlessSamples.FlowsPath).Body;
        Assert.Contains(ReturnUrl, flow, StringComparison.Ordinal);
    }

    /// <summary>A hosted page that is not GoCardless's own is never given to the payer.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task BeginSaveMethodAsync_ForeignHostedPage_IsRefused()
    {
        using var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.BillingRequestsPath,
            HttpStatusCode.Created,
            GoCardlessSamples.BillingRequest("pending", null));
        harness.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.FlowsPath,
            HttpStatusCode.Created,
            GoCardlessSamples.Flow("https://evil.example.test/flow"));

        var failure = await Assert.ThrowsAsync<GoCardlessRejectedException>(
            () => harness.Gateway.BeginSaveMethodAsync(
                new SaveMethodContext(GoCardlessSamples.CustomerId, ReturnUrl), CancellationToken.None));

        Assert.Equal(GoCardlessRejection.ForeignHostedPage, failure.Rejection);
    }

    /// <summary>A return address that is not https, and a blank customer, are refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task BeginSaveMethodAsync_BadContext_IsRefusedBeforeAnyCall()
    {
        using var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.BeginSaveMethodAsync(
                new SaveMethodContext(GoCardlessSamples.CustomerId, "http://shop.example.test/methods"),
                CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.BeginSaveMethodAsync(new SaveMethodContext(" ", ReturnUrl), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A finished session answers the mandate as a bank account method, the same on every call, which is the promise the
    /// SDK checks with its own contract helper.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CompleteSaveMethodAsync_FulfilledSession_AnswersTheSameBankMethodEveryTime()
    {
        using var harness = new GatewayHarness();
        GivenASession(harness, "fulfilled", GoCardlessSamples.MandateId);
        GivenAMandate(harness);

        var result = await StoredCredentialContract.AssertCompleteSaveMethodIsIdempotentAsync(
            harness.Gateway, GoCardlessSamples.BillingRequestId, 3, CancellationToken.None);

        Assert.True(result.Saved);
        Assert.Equal(
            new SavedMethod(GoCardlessSamples.MandateId, "Synthetic Bank", "11", 0, 0, false)
            {
                Kind = SavedMethodKind.Mandate,
            },
            result.Method);
    }

    /// <summary>A session that is abandoned, still open or cancelled saved nothing, and says so every time.</summary>
    /// <param name="status">The billing request status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("pending")]
    [InlineData("ready_to_fulfil")]
    [InlineData("fulfilling")]
    [InlineData("cancelled")]
    public async Task CompleteSaveMethodAsync_UnfinishedSession_SavesNothing(string status)
    {
        using var harness = new GatewayHarness();
        GivenASession(harness, status, null);

        var result = await StoredCredentialContract.AssertCompleteSaveMethodIsIdempotentAsync(
            harness.Gateway, GoCardlessSamples.BillingRequestId, 2, CancellationToken.None);

        Assert.False(result.Saved);
        Assert.Null(result.Method);
    }

    /// <summary>A session that GoCardless does not know saved nothing and never throws.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CompleteSaveMethodAsync_UnknownSession_SavesNothing()
    {
        using var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            HttpStatusCode.NotFound,
            GoCardlessSamples.ResourceNotFoundError);

        var result = await harness.Gateway.CompleteSaveMethodAsync(
            GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.False(result.Saved);
    }

    /// <summary>A mandate the bank refused or the payer cancelled is not a method that was saved.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CompleteSaveMethodAsync_MandateThatCannotBeCharged_SavesNothing()
    {
        using var harness = new GatewayHarness();
        GivenASession(harness, "fulfilled", GoCardlessSamples.MandateId);
        GivenAMandate(harness, "failed");

        var result = await harness.Gateway.CompleteSaveMethodAsync(
            GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.False(result.Saved);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, GoCardlessSamples.BankAccountsPath));
    }

    /// <summary>An answer for another billing request is never read as the session that was asked for.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CompleteSaveMethodAsync_AnswerForAnotherBillingRequest_Throws()
    {
        using var harness = new GatewayHarness();
        var other = GoCardlessSamples.BillingRequest("fulfilled", null, "BRQ0000OTHER", GoCardlessSamples.MandateId);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, other);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CompleteSaveMethodAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None));
    }

    /// <summary>
    /// The methods are the mandates that can be charged, with bank name and last digits, and without an expiry; the
    /// newest is the default when none was chosen.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListMethodsAsync_ChargeableMandates_AreListedNewestAsDefault()
    {
        using var harness = new GatewayHarness();
        var list = GoCardlessSamples.MandateList(
            GoCardlessSamples.MandateObject(),
            GoCardlessSamples.MandateObject("cancelled", id: "MD0000GONE"),
            GoCardlessSamples.MandateObject("submitted", id: "MD0000SECOND"));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.MandatesPath, HttpStatusCode.OK, list);
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.BankAccountsPath, HttpStatusCode.OK, GoCardlessSamples.BankAccountList());
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.CustomerPath, HttpStatusCode.OK, GoCardlessSamples.Customer());

        var methods = await harness.Gateway.ListMethodsAsync(GoCardlessSamples.CustomerId, CancellationToken.None);

        Assert.Equal(
            new[]
            {
                new SavedMethod(GoCardlessSamples.MandateId, "Synthetic Bank", "11", 0, 0, true)
                {
                    Kind = SavedMethodKind.Mandate,
                },
                new SavedMethod("MD0000SECOND", "Synthetic Bank", "11", 0, 0, false)
                {
                    Kind = SavedMethodKind.Mandate,
                },
            },
            methods);
        var listed = harness.Handler.Requests.First(r => r.Path == GoCardlessSamples.MandatesPath);
        Assert.Contains("customer=" + GoCardlessSamples.CustomerId, listed.Query, StringComparison.Ordinal);
    }

    /// <summary>The mandate the host chose as the default is the one flagged, not the newest.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListMethodsAsync_ChosenDefault_IsFlagged()
    {
        using var harness = new GatewayHarness();
        var list = GoCardlessSamples.MandateList(
            GoCardlessSamples.MandateObject(), GoCardlessSamples.MandateObject(id: "MD0000SECOND"));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.MandatesPath, HttpStatusCode.OK, list);
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.BankAccountsPath, HttpStatusCode.OK, GoCardlessSamples.BankAccountList());
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.CustomerPath,
            HttpStatusCode.OK,
            GoCardlessSamples.Customer("MD0000SECOND"));

        var methods = await harness.Gateway.ListMethodsAsync(GoCardlessSamples.CustomerId, CancellationToken.None);

        Assert.Equal(new[] { "MD0000SECOND" }, methods.Where(m => m.IsDefault).Select(m => m.MethodRef).ToArray());
    }

    /// <summary>A customer with no mandate that can be charged has no methods, and nothing else is asked.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListMethodsAsync_NoChargeableMandate_ListsNothingAndAsksNothingElse()
    {
        using var harness = new GatewayHarness();
        var list = GoCardlessSamples.MandateList(GoCardlessSamples.MandateObject("cancelled"));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.MandatesPath, HttpStatusCode.OK, list);

        var methods = await harness.Gateway.ListMethodsAsync(GoCardlessSamples.CustomerId, CancellationToken.None);

        Assert.Empty(methods);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>The default is kept in the metadata of the customer, for a mandate that is the customer's own.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SetDefaultMethodAsync_OwnMandate_RecordsItInTheCustomerMetadata()
    {
        using var harness = new GatewayHarness();
        GivenAMandate(harness);
        harness.Handler.Reply(
            HttpMethod.Put, GoCardlessSamples.CustomerPath, HttpStatusCode.OK, GoCardlessSamples.Customer());

        await harness.Gateway.SetDefaultMethodAsync(
            GoCardlessSamples.CustomerId, GoCardlessSamples.MandateId, CancellationToken.None);

        var update = harness.Handler.Requests.Single(r => r.Method == HttpMethod.Put);
        Assert.Equal("{\"customers\":{\"metadata\":{\"defaultMandate\":\"MD0000SYNTHETIC1\"}}}", update.Body);
    }

    /// <summary>A mandate of another customer, or one that cannot be charged, is never made the default.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SetDefaultMethodAsync_ForeignOrDeadMandate_IsRefusedAndNothingIsWritten()
    {
        using var foreign = new GatewayHarness();
        foreign.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.MandatePath,
            HttpStatusCode.OK,
            GoCardlessSamples.Mandate(customerId: "CU0000OTHER"));
        using var dead = new GatewayHarness();
        GivenAMandate(dead, "cancelled");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => foreign.Gateway.SetDefaultMethodAsync(
                GoCardlessSamples.CustomerId, GoCardlessSamples.MandateId, CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => dead.Gateway.SetDefaultMethodAsync(
                GoCardlessSamples.CustomerId, GoCardlessSamples.MandateId, CancellationToken.None));

        Assert.DoesNotContain(foreign.Handler.Requests, r => r.Method == HttpMethod.Put);
        Assert.DoesNotContain(dead.Handler.Requests, r => r.Method == HttpMethod.Put);
    }

    /// <summary>A mandate that can be charged is cancelled at GoCardless.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RemoveMethodAsync_ChargeableMandate_CancelsIt()
    {
        using var harness = new GatewayHarness();
        GivenAMandate(harness);
        harness.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.MandateCancelPath,
            HttpStatusCode.OK,
            GoCardlessSamples.Mandate("cancelled"));

        await harness.Gateway.RemoveMethodAsync(
            GoCardlessSamples.CustomerId, GoCardlessSamples.MandateId, CancellationToken.None);

        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.MandateCancelPath));
    }

    /// <summary>Removing a mandate that is already gone changes nothing and does not ask GoCardless to cancel it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RemoveMethodAsync_MandateAlreadyGone_DoesNothing()
    {
        using var harness = new GatewayHarness();
        GivenAMandate(harness, "cancelled");

        await harness.Gateway.RemoveMethodAsync(
            GoCardlessSamples.CustomerId, GoCardlessSamples.MandateId, CancellationToken.None);

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>A mandate of another customer is never cancelled, and neither is one GoCardless refuses to cancel.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RemoveMethodAsync_ForeignMandateOrRefusedCancel_Throws()
    {
        using var foreign = new GatewayHarness();
        foreign.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.MandatePath,
            HttpStatusCode.OK,
            GoCardlessSamples.Mandate(customerId: "CU0000OTHER"));
        using var refused = new GatewayHarness();
        GivenAMandate(refused);
        refused.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.MandateCancelPath,
            HttpStatusCode.UnprocessableEntity,
            GoCardlessSamples.Error("invalid_state", "cancellation_failed"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => foreign.Gateway.RemoveMethodAsync(
                GoCardlessSamples.CustomerId, GoCardlessSamples.MandateId, CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => refused.Gateway.RemoveMethodAsync(
                GoCardlessSamples.CustomerId, GoCardlessSamples.MandateId, CancellationToken.None));

        Assert.DoesNotContain(foreign.Handler.Requests, r => r.Method == HttpMethod.Post);
    }
}
