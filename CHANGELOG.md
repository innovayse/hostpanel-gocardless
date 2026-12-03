# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0]

### Added

- A payment that fails or is charged back after it was confirmed reopens the invoice (innovayse/hostpanel#1085). A signed `payments` webhook event with the action `failed` or `charged_back` is traced to its billing request at GoCardless (the payment, its mandate, then the billing requests of the customer, at most 10 pages) and the host is asked to read that order. A look-up that fails answers 503 so GoCardless retries. The webhook still reverses nothing itself.

### Changed

- `GetStatusAsync` reports a `failed` or `charged_back` payment as `GatewayPaymentState.Reversed` instead of `Declined`, so a host that recorded the payment reverses it and reopens the invoice once. A stored charge still reads these as `Declined`.
- Built on `Hostpanel.Sdk` 3.19.0; `minHostVersion` is 0.12.0, the first host that ships it.


## [1.3.0]

### Added

- A webhook. The plugin declares the `endpoints` capability and the callback route `POST /webhook`, and two secret settings, `sandbox_webhook_secret` and `live_webhook_secret`. A delivery is accepted only when its `Webhook-Signature` matches the HMAC-SHA256 of the raw body under the secret of the active mode. A `billing_requests` event that fulfils, cancels or fails a billing request makes the plugin ask the host to read that order now, so a finished payment is seen at once. The webhook never marks anything paid, the host still reads the state from GoCardless. Other events are acknowledged and ignored.
- The hosted page is prefilled with the payer's name, billing country and phone number as well as the e-mail address, when the host knows them. A value of the wrong shape is left out.

### Notes

- Refunding by the transaction id of the host is not done: GoCardless does not document that the metadata of a payment request is copied to the payment, so the payment could not be proved to belong to the order. Refunds still go through the billing request.
- Payment events of the webhook are not used, because a payment has no link to its billing request.

## [1.2.0]

### Changed

- Built on `Hostpanel.Sdk` 3.11.0. `minHostVersion` is now 0.8.0, the first host release that ships `Hostpanel.Sdk` 3.11.0. The plugin sets `SavedMethod.Kind`, a member an older host does not have, and no longer carries its own refund overload without a refund id, which on an older host is abstract, so the plugin would fail to load there.
- A saved bank debit mandate is now reported with the kind `Mandate` instead of the default `Card`, so a host that reads the kind of a saved method no longer shows a mandate as a card.

### Removed

- The refund overload without a refund id. It only refused, and the SDK now gives it a default body that refuses the same way, so a refund still needs the host's refund id and nothing is sent without it.

## [1.1.0]

The plugin stays on `Hostpanel.Sdk` 3.7.0. The pin moves only when the SDK changes tracked in `innovayse/hostpanel-sdk#95` have been released, because the webhook, the reversal after a paid payment and the retry hook of the issue need them.

### Added

- Saved bank debit mandates. The plugin implements `IStoredCredentialPlugin` and declares the `storedCredentials` capability. A client's GoCardless customer is created once, a payer saves a mandate on the GoCardless hosted pages, the methods are listed with the bank name and the last digits of the account, one can be made the default, and one can be removed. A stored charge takes a payment against the mandate, is pending while the debit is submitted and succeeded once GoCardless confirms it, and can be found again by the host's idempotency key.
- A payment can save the mandate in the same authorisation: when the host asks to save the payment method, the billing request also asks for a mandate for the host's customer, and the paid status carries it as the saved method.
- Cancel through `IPaymentCancelPlugin`: a billing request nobody finished is cancelled whole, and a fulfilled one is cancelled through its payment while GoCardless still allows it.
- Test Connection through `IPluginStatus`, using one read of the creditors. The report is a fixed sentence.
- The hosted page is prefilled with the payer's e-mail address and the language of the instruction, when it is one GoCardless lists.

### Changed

- A fulfilled billing request that names no payment is now declined, with a warning, instead of staying pending for ever.
- The README lists what is not done yet and why, and the assumptions to verify in the sandbox now include the new calls.

## [1.0.1]

### Changed

- Built on `Hostpanel.Sdk` 3.7.0.
- The HTTP steps go through the SDK `PluginHttp`: the bounded read of an answer, the check of where it came from, the 30 second deadline on the injected clock and the wrapping of a refused or dropped connection. The plugin's own copies of these steps are removed. The plugin keeps its own error type, to which every fault is mapped in one place. The warning for a call that could not be reached now names the fault, `Transport`, instead of the exception type.
- The tests use the SDK `PluginHttpContract` to check that the client does not follow a redirect.

## [1.0.0]

The first release; the version in `plugin.json` and the project is 1.0.0, and the release tag is `v1.0.0`.

### Added

- GoCardless payment gateway plugin published by Innovayse, built against `Hostpanel.Sdk` 3.5.0, manifest version 2.
- Payments through a GoCardless billing request and its hosted page flow: the payer pays by instant bank payment or, when the fallback setting is on and the
  bank cannot do that, by bank debit. The payer is redirected only to the hosted page host of the configured environment, and the billing request id is the gateway order id.
  A retry of the same create request meets its own earlier billing request, and a retry of a refund its own earlier refund, through the idempotency key.
- A status read through the billing request and the payment it created. `Paid` only when GoCardless says the payment is `confirmed` or `paid_out`, with the
  payment id as transaction id, a known currency and a known positive amount. `pending_customer_approval`, `pending_submission`, `submitted` and unknown statuses
  are `Pending`; `cancelled`, `customer_approval_denied`, `failed` and `charged_back` are `Declined`. Only a billing request GoCardless says does not exist (404 with `invalid_api_usage` and `resource_not_found`) is declined; a payment that fails or is charged back is also logged as a warning;
  every other refusal and every outage is raised.
- Full and partial refunds of a confirmed or paid out payment, safe to retry: a digest of the host's refund id is the `Idempotency-Key` and the id itself is kept in the refund's metadata,
  the new refunded total goes to GoCardless as `total_amount_confirmation`, a retry is recognised by the refunded total GoCardless reports, and a total that
  cannot be read throws and sends nothing. The overload without a refund id is not supported.
- Typed settings: mode, sandbox and live access tokens (secrets, trimmed and checked against the mode), currency (EUR or GBP) and the bank debit fallback, with
  English, Russian and Armenian texts. The sandbox and the live environment have their own API host, token and hosted page host, and never mix.
- No webhook, no route, no capability and no external origin: the SDK gives a callback no way to settle a payment, so settlement is the host's polling of the status.
- Status words are read by exact match with the documented snake case spelling, a payment description is cut to 100 characters, and a failure of a call carries a kind (vendor error, unreadable body, timeout, transport, redirected away, rate limited for 429, server error for 5xx), no inner exception, and only error codes of the shape `[a-z0-9_]{1,64}`, never GoCardless free text. The plugin's own refusals (a payer address that is not a hosted page, a refund that did not happen) are a separate failure type.
- Every call is limited to 30 seconds and an answer is read only up to 1 MiB, with the headers read first. An answer from another host than the one called is never read.
- Amounts are whole numbers of minor units that fit a 32-bit integer, as GoCardless takes them; nothing is rounded and an amount outside the range is refused.
- A billing request unknown under the token of the mode but known under the token of the other mode is raised as a mode mismatch.
- The plugin icon, the cover and the screenshots show the official GoCardless logo from the GoCardless brand guidelines, unaltered.
- Marketplace listing: a cover and three screenshots of 1600 by 1000 pixels in `screenshots/`, with their SVG sources in `design/`, shipped in the package. `PluginListingTests` pins the tags and the images.
- Unit tests over a fake HTTP handler, a layer architecture test, the house rules in `rules/`, `ci.yml` and a signed `release.yml`.
