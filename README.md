# Hostpanel GoCardless plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Discord](https://discord.gg/NfqTkyTgD)

**Configuration.** The settings are listed below. For how payment gateways are set up and how online payments are confirmed, see the [payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) in the Hostpanel documentation.

A payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse. Clients pay an invoice on GoCardless's own hosted pages,
by instant bank payment or, when the bank cannot do that and the fallback is on, by bank debit. The plugin reports the payment's state to the host, refunds a settled payment
on request, cancels a payment that has not settled, keeps a client's bank debit mandate as a saved method that the host can charge later, and tells the host whether the access token works. It is an external plugin: a separate .NET class library that references only the published `Hostpanel.Sdk` package.

- Plugin id: `gocardless`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- API: GoCardless API, version header `GoCardless-Version: 2015-07-06`, `https://api.gocardless.com` (live) and `https://api-sandbox.gocardless.com` (sandbox).
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

| Host operation | GoCardless API | Notes |
|---|---|---|
| Start a payment | `POST /billing_requests`, then `POST /billing_request_flows` | A billing request with one payment request (the amount as a whole number of minor units, the currency, a description that is the invoice text or else the order number, cut to 100 characters, a limit the plugin chose because the API reference states none) and `fallback_enabled` from the setting, with the order number in `metadata`. The flow sends the payer back to the host's return address when it ends and when there is no way forward in it. The payer is redirected to the flow's `authorisation_url`, and only an `https` address on exactly the hosted page host of the configured environment (`pay.gocardless.com` live, `pay-sandbox.gocardless.com` sandbox) is ever returned to the host. The return address must be an absolute `https` address. The billing request id is the gateway order id. The billing request's `Idempotency-Key` is a digest of the order number, amount, currency, return address and fallback choice: a retry meets its own earlier billing request (GoCardless answers `409 idempotent_creation_conflict` naming it, and the plugin reads that billing request), and a changed request never gets an earlier one back. The flow takes no idempotency key. The payer's e-mail address goes to the flow as `prefilled_customer.email` and the language as `language`, only when it is one of `da`, `de`, `en`, `es`, `fr`, `it`, `nb`, `pt`, `sl`, `sv`; any other language is left out so the page keeps its default. The payer's name (the last word is the surname, the rest the first name), billing country (two letters) and phone number (digits with an optional plus, spaces and punctuation removed) go to the same `prefilled_customer` as `given_name`, `family_name`, `country_code` and `phone_number` when the host knows them and they have that shape; a value that does not is left out. The e-mail address, name and phone number are never logged. When the host asks to save the payment method, the billing request also carries a `mandate_request` in the same currency and `links.customer`, and the key digest includes that customer. |
| Read the status | `GET /billing_requests/{id}`, then `GET /payments/{id}` | See "Payment states" below. A billing request GoCardless says does not exist (HTTP 404 with the error type `invalid_api_usage` and the reason `resource_not_found`) is `Declined`; any other 404, such as one from a proxy, is raised. It stays `Declined` unless the token of the other mode is saved and knows it: then the plugin raises a clear mode mismatch error, because the payment was made in the other mode. Every other refusal (401, 403, 422, 429) and an outage are raised, never read as a state, so the host asks again. |
| Refund | `GET` billing request, `GET` payment, then `POST /refunds` (and `GET /refunds?payment=` on a retry) | Full or partial, only for a `confirmed` or `paid_out` payment. See "Refunds" below. |
| Cancel | `GET /billing_requests/{id}`, then `POST /billing_requests/{id}/actions/cancel` or `GET /payments/{id}` and `POST /payments/{id}/actions/cancel` | `IPaymentCancelPlugin`. A `pending` or `ready_to_fulfil` billing request is cancelled whole. A fulfilled one is cancelled through its payment, and only while the payment is `pending_submission`. Money that is submitted, collected or finished is `NotCancellable` and a refund is the way back. A cancelled billing request or payment answers `AlreadyCancelled`. A refusal of the state (HTTP 422 or 409 with `invalid_state` or `cancellation_failed`) is `NotCancellable`; every other failure is raised. |
| Test Connection | `GET /creditors?limit=1` | `IPluginStatus`. Healthy when the token is accepted, degraded when GoCardless rate limits the call, unavailable when it refuses the token (401 or 403) or cannot be reached. The report is a fixed sentence and never carries a token or GoCardless's words. Incomplete settings are reported without a call. |
| Create the customer | `POST /customers` | `IStoredCredentialPlugin.EnsureCustomerAsync`. The host's client reference goes in `metadata` and the e-mail address when there is one; the name is left to the hosted page. The key is a digest of the client reference, and a repeat reads the customer GoCardless names in its `idempotent_creation_conflict` answer. |
| Save a method | `POST /billing_requests` with only a `mandate_request` and `links.customer`, then `POST /billing_request_flows` | `BeginSaveMethodAsync` in redirect mode. The billing request id is the session id. No idempotency key, because every attempt is its own billing request. |
| Finish saving | `GET /billing_requests/{id}`, `GET /mandates/{id}`, `GET /customer_bank_accounts?customer=` | `CompleteSaveMethodAsync`. A fulfilled billing request with a mandate that can be charged is the saved method; anything else (still open, cancelled, unknown to GoCardless, a mandate that failed) is `Saved = false`, so asking again gives the same answer. |
| List methods | `GET /mandates?customer=`, `GET /customer_bank_accounts?customer=`, `GET /customers/{id}` | A mandate that is `pending_submission`, `submitted` or `active` is a method. The bank name is the brand and the last digits of the account number are `Last4`; a bank account does not expire, so the expiry month and year are 0. The default is the mandate kept in the customer's metadata, else the first one the list gives. Only the first 500 mandates and bank accounts are read. |
| Default, remove | `PUT /customers/{id}`, `POST /mandates/{id}/actions/cancel` | The default is kept as `defaultMandate` in the customer's metadata. A mandate is read first and only touched when it belongs to the customer, so one client's method can never act on another's. Removing a mandate that can no longer be charged does nothing. |
| Charge a method | `GET /mandates/{id}`, then `POST /payments` | The mandate must be the customer's and able to be charged. The payment carries the amount, currency, the invoice reference as `description`, `links.mandate`, the host's key in `metadata.chargeKey` and a digest of that key as `Idempotency-Key`. A payment GoCardless accepts is `Pending` while it is submitted, and `Succeeded` once it is `confirmed` or `paid_out`. An HTTP 422 answer is `Declined`; a rate limit, an outage and a timeout are raised, because the outcome is not known. Only the currency the plugin is set to charge in is charged. |
| Find a charge | `GET /payments?customer=&limit=500` | The payments of the customer are read newest first, following `after`, and the one whose `metadata.chargeKey` is the host's key is mapped like any payment. At most ten pages are read; a customer with more payments than that gets an exception instead of "not found". |

Amounts: GoCardless takes and reports whole numbers of the currency's minor unit that fit a 32-bit integer, which is the host's own unit, so nothing is converted or rounded. An amount that is zero,
negative or above 2147483647 is refused before any call, and a reported amount outside that range is never read as paid.

## Payment states

A bank debit settles days after it is created, so the plugin reports a payment as paid only when GoCardless says it is collected. The payment status words map like this:

| GoCardless payment status | Host state | Why |
|---|---|---|
| `confirmed` | `Paid` | GoCardless has confirmed the payment as collected. |
| `paid_out` | `Paid` | The payment is included in a payout to the merchant. |
| `pending_customer_approval` | `Pending` | GoCardless waits for the payer. |
| `pending_submission` | `Pending` | Created, not yet submitted to the banks. |
| `submitted` | `Pending` | Submitted to the banks and still able to fail. |
| any status this plugin does not know | `Pending` | Never read as success. |
| `cancelled` | `Declined` | The payment was cancelled. |
| `customer_approval_denied` | `Declined` | The payer denied approval. |
| `failed` | `Reversed` | The payment failed, possibly late, after it was confirmed. A warning is logged. A host that recorded the payment reverses it and reopens the invoice; to one that did not it is not paid. |
| `charged_back` | `Reversed` | The payer had the money returned under the Direct Debit Guarantee. A warning is logged, and the host reverses a recorded payment as for `failed`. |

The billing request comes first: `pending`, `ready_to_fulfil`, `fulfilling` and unknown statuses are `Pending` (the payment is not read), `cancelled` is `Declined`, and `fulfilled` names the payment that is then read.

A `Paid` answer carries the payment id as transaction id, the amount in minor units and the numeric currency, which the host compares with the invoice, and only when the answer checks out:
the billing request and the payment answered are the ones asked for, the currency is one the plugin knows (EUR or GBP) and the amount is a known positive number. Anything else that says `confirmed` or `paid_out`,
and an answer for another billing request or payment, is `Pending` and logs a warning, so it credits nothing. A fulfilled billing request that names no payment is `Declined` with a warning: GoCardless has the status `fulfilling` for the time it is still creating the payment, so a fulfilled request with no payment will never get one.

When a paid billing request also created a mandate (the payer chose to save the method), the status carries it as `SavedMethod`. A mandate that cannot be read never fails the payment: it is logged and no method is reported.

Status words are read by exact match with the snake case spelling GoCardless documents; a word with another case, a sign, spaces, a number or a list of words is unknown and so `Pending`.

GoCardless can still report `failed` for a payment it confirmed, when a bank sends its failure late, and `charged_back` after it was paid out. The webhook (below) asks the host to read the order when that happens, and the status read then answers `Reversed` (SDK 3.19.0), so the host reverses the payment it recorded and reopens the invoice, once.

## Refunds

- The billing request is read, then its payment. Only a `confirmed` or `paid_out` payment in a known currency is refunded, and only when the answer is the one asked for.
- The payment's `amount_refunded` is the total GoCardless has refunded. A total that is missing, negative or above 2147483647 cannot be trusted: the refund throws and sends nothing.
- When that total already reaches the host's `AlreadyRefundedMinor` plus this amount, the refund is a retry. The plugin lists the payment's refunds (`GET /refunds?payment={id}&limit=500`) and answers the reference of the one that carries the host's refund id in its `metadata` and is `created`, `pending_submission`, `submitted` or `paid`.
  When none does, or the list has more than one page and the id is not on the first, the refund throws and sends nothing, because the total cannot be attributed to this refund.
- Otherwise the refund is sent: the amount, `total_amount_confirmation` (the refunded total plus this amount, which GoCardless refuses when it does not match what it has refunded), the payment link, the host's refund id in `metadata`, and a digest of the host's refund id as the `Idempotency-Key`. A repeat that meets its own earlier refund (GoCardless answers `409 idempotent_creation_conflict` naming it, as the API reference describes for every create call) reads that refund with `GET /refunds/{id}` and answers it.
- A refund made in the GoCardless dashboard raises `amount_refunded` too. A host refund made after it can look like a retry of a refund that never happened, and then throws and sends nothing instead of paying twice; the administrator reconciles it by hand.
- A refund GoCardless reports as `cancelled`, `bounced`, `funds_returned` or in an unknown status is raised, never reported as done.
- The overload of `RefundAsync` without a refund id throws `NotSupportedException`: the host calls the one with the refund id, and a repeat without an id could not be told from a new refund.
- A refund request that times out or cannot reach GoCardless is raised, never reported as done, although GoCardless may have made the refund. The host's retry then finds it: the refunded total already reaches the amount, and the refund is looked up by the host's refund id.

## Calls to GoCardless

- **Timeout.** One call may take 30 seconds. After that it is raised as a timeout, which is never read as a state: a status read is asked again by the host, and a refund is a retry as described above.
- **Size.** An answer is read only up to 1 MiB (1,048,576 bytes), for a success and for a failure alike. The headers are read first. An answer that announces more is refused without reading its body, and one that does not announce its length is read in steps and abandoned as soon as it passes the limit. Either way the call is raised as an unreadable body.
- **Redirects.** The HTTP client of the host follows redirects on its own and this plugin cannot switch that off, so a redirect cannot be stopped before the request is repeated at the new address. What the plugin guarantees is that the final answer must come from the host that was called, over `https`; an answer from any other host, or one that does not say where it came from, is never read and is raised as redirected away.
- **What a failure shows.** A failure carries the operation, its kind (a refusal, an unreadable answer, a timeout, a connection failure, an answer from another host, `429` rate limited, or a `5xx` server error), the HTTP status and the error type and reason codes when they have the shape of a code, and nothing else: no inner exception, no response body, no token. A connection failure, including one while the answer body is read, is logged with the exception type only; a timeout is logged with the operation only.

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `mode` | select: `sandbox`, `live` | yes | Which environment is used: its API host, its token and its hosted pages. An empty value means sandbox; any other value is refused, so a typo cannot reach live money. |
| `sandbox_access_token` | secret | for sandbox mode | The access token of the GoCardless sandbox account, starting with `sandbox_`. Stored encrypted by the host and never logged. |
| `live_access_token` | secret | for live mode | The access token of the live account, starting with `live_`. A token that does not start with the prefix of the active mode is refused before any call. |
| `currency` | select: `EUR`, `GBP` | yes | The one currency the plugin charges in. The host offers GoCardless only for invoices in this currency. |
| `sandbox_webhook_secret` | secret | for the sandbox webhook | The secret of the webhook endpoint created in the GoCardless sandbox. Stored encrypted by the host and never logged. |
| `live_webhook_secret` | secret | for the live webhook | The secret of the webhook endpoint created in the live account. |
| `bank_debit_fallback` | boolean, default on | no | Whether a payer whose bank cannot do an instant bank payment may pay by bank debit. An empty value means on; any value other than `true` or `false` is refused. |

The token of the inactive mode may stay empty, but when it is saved the plugin uses it for one extra look at the other environment's host, to tell a payment made in the other mode from one that does not exist.
The sandbox host never receives the live token and the live host never receives the sandbox token. A token is trimmed before it is used.

## Webhook

The plugin declares the `endpoints` capability and one callback route, `POST /webhook`, and no external origin. In GoCardless, create a webhook endpoint that points to the callback address of this route and save its secret in `sandbox_webhook_secret` or `live_webhook_secret`, for the mode that is active.
A delivery is accepted only when its `Webhook-Signature` header is the HMAC-SHA256 of the raw body keyed with that secret, compared in constant time. A wrong signature is answered with 498, which GoCardless does not retry, an unreadable body with 400, and a missing secret with 503, so GoCardless delivers again once the secret is saved.
The webhook never settles a payment. A `billing_requests` event with the action `fulfilled`, `cancelled` or `failed` makes the plugin ask the host to read that order now (`RequestOrderReadAsync`, with the billing request id of `links.billing_request`), and the host then calls `GetStatusAsync`, which reads GoCardless's own state. Every other event is acknowledged and ignored. A repeated delivery only repeats a harmless request. A host that cannot be asked to read an order still accepts the delivery and reads the order on its own schedule.
A `payments` event with the action `failed` or `charged_back` links only the payment (`links.payment`), and a payment does not link back to its billing request. The plugin therefore reads the payment (`GET /payments/{id}`), its mandate (`GET /mandates/{id}`) and the billing requests of the mandate's customer (`GET /billing_requests?customer=`, at most 10 pages), and asks the host to read the billing request whose `links.payment_request_payment` is the payment. Nothing from the delivery but the payment id is trusted, and the host reverses nothing until its own `GetStatusAsync` answers `Reversed`. A look-up that fails is answered with 503 so GoCardless delivers again; a payment from no billing request (a stored charge) asks for nothing. Other payment events are acknowledged and ignored.

## Not done yet

- Webhook events for mandates and refunds, a reversal of a stored charge (which the host does not track as a gateway order), and a hook to retry a failed debit (`POST /payments/{id}/actions/retry`) need an SDK change, tracked in `innovayse/hostpanel-sdk#95`.
- A requested charge date on a stored charge, and fee and payout fields on the status (`GET /payouts`, `GET /payout_items`), need the same SDK change.
- Other currencies than the one currency setting. The host asks `AcceptsCurrency` for hosted payments and stored charges alike, and `CreatePaymentAsync` is given no currency, so widening it would let an invoice in another currency be charged in the configured one. It needs an SDK change that tells the two apart.
- GoCardless `instalment_schedules` for pre-agreed split payments, because the SDK has no contract for them. `subscriptions` are not used on purpose: the host owns the billing cycle and would bill twice.
- The shared reading of the mode, currency and token prefix is still in the plugin, because the SDK has no shared helper for it yet.

## Assumptions to verify in the sandbox

These follow GoCardless's published API reference and client libraries and have not been run against GoCardless from this repository, because the tests never reach the network:

- A billing request with only a `payment_request` is an instant bank payment, and with `fallback_enabled` a payer whose bank cannot do that can pay by Direct Debit, and that Direct Debit payment is the one named by `links.payment_request_payment` of the fulfilled billing request.
- The hosted pages are on `pay.gocardless.com` (live) and `pay-sandbox.gocardless.com` (sandbox). If the flow answers another host, creating a payment fails closed and the host list in `GoCardlessHosts` must change.
- Access tokens start with `sandbox_` for the sandbox and `live_` for live.
- A repeated create call with an idempotency key answers `409` with the error reason `idempotent_creation_conflict` and `links.conflicting_resource_id` (this is how the official client libraries recognise it), and a refund keeps that key long enough to cover the retries of one host refund.
- A resource that does not exist answers HTTP 404 with the error type `invalid_api_usage` and the reason `resource_not_found`.
- `payment_request` takes `GBP` and `EUR` only; GBP for payers in the UK and EUR for payers in the supported euro area countries.
- The refunds list can be filtered by `payment` and returns the `metadata` of each refund, and a refund answers its `status` with one of the words listed above.
- Refunds are enabled on the GoCardless account that the token belongs to, and the creditor has enough balance for them.
- The sandbox moves a payment to `confirmed` without waiting days, as a real bank debit would.
- A billing request with both a `payment_request` and a `mandate_request` is accepted for GBP and EUR, and its fulfilled form names both `links.payment_request_payment` and `links.mandate_request_mandate`.
- A billing request with only a `mandate_request` and `links.customer` is accepted without a scheme, and the hosted page lets the payer's bank decide it.
- A `POST` to an action such as `/actions/cancel` takes the body `{"data":{}}`, and a cancel of something that can no longer be cancelled answers HTTP 422 or 409 with the error type `invalid_state` or the reason `cancellation_failed`.
- `GET /mandates` and `GET /payments` return the newest resource first, and a `limit` of 500 is accepted.
- A payment can be created against a mandate that is `pending_submission` or `submitted`, and an invalid payment answers HTTP 422 (for example with the reason `mandate_is_inactive`).
- A `PUT /customers/{id}` with only `metadata` is accepted, and it may replace the whole metadata object, which is why the default mandate is the only member written there after the customer is created.
- The `language` of a billing request flow takes the codes `da`, `de`, `en`, `es`, `fr`, `it`, `nb`, `pt`, `sl` and `sv`. GoCardless lists these as customer languages for its CSV import; the API reference only says ISO 639-1.
- A `PUT` of `metadata` on a mandate merges the given members into the existing metadata rather than replacing the whole object.
- `GET /creditors` is readable with every access token that can create a billing request.
- A payment request description of up to 100 characters is accepted.
- Instant bank payments reach `confirmed` (the status the plugin treats as collected) rather than stopping at `submitted`.
- The billing request flow takes `prefilled_customer` with `given_name`, `family_name`, `country_code` (ISO 3166-1 alpha-2) and `phone_number`, and a `phone_number` of digits with an optional leading plus (the plugin drops any other text) is accepted and shown to the payer.
- A payment does not link back to its billing request, so the order cannot be found from a payment event; the plugin finds the payment only through the fulfilled billing request (`links.payment_request_payment`).

## Marketplace listing

The cover and three screenshots are in `screenshots/` and ship in the package, each 1600 by 1000 pixels; their editable SVG sources are in `design/`. Only generic example data is shown.

## Brand assets

The plugin icon, the cover and the screenshots show the official GoCardless logo, unaltered: the symbol in the icon, and the black and white wordmark in the cover and the screenshots. It comes from the GoCardless brand guidelines, https://brand.gocardless.com/logo (files `GC-Symbol.svg`, `gocardless-wordmark-black.svg` and `gocardless-wordmark-white.svg` under `https://brand.gocardless.com/_assets/`). The icon adds only a `role` and a `title`. The GoCardless name and logo belong to GoCardless Ltd and are used here only to identify the service this plugin connects to; they are not licensed under this repository's license.

## Development

Rules for changing this repository are in [rules/](rules/README.md). Build and test in a container with the repository's `.editorconfig`; warnings are errors:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

Releases are made only by a maintainer, as described in [rules/plugin.md](rules/plugin.md).
