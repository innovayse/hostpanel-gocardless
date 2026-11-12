# Hostpanel GoCardless plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Discord](https://discord.gg/NfqTkyTgD)

**Configuration.** The settings are listed below. For how payment gateways are set up and how online payments are confirmed, see the [payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) in the Hostpanel documentation.

A payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse. Clients pay an invoice on GoCardless's own hosted pages,
by instant bank payment or, when the bank cannot do that and the fallback is on, by bank debit. The plugin reports the payment's state to the host and refunds a settled payment
on request. It is an external plugin: a separate .NET class library that references only the published `Hostpanel.Sdk` package.

- Plugin id: `gocardless`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.7.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- API: GoCardless API, version header `GoCardless-Version: 2015-07-06`, `https://api.gocardless.com` (live) and `https://api-sandbox.gocardless.com` (sandbox).
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

| Host operation | GoCardless API | Notes |
|---|---|---|
| Start a payment | `POST /billing_requests`, then `POST /billing_request_flows` | A billing request with one payment request (the amount as a whole number of minor units, the currency, a description that is the invoice text or else the order number, cut to 100 characters, a limit the plugin chose because the API reference states none) and `fallback_enabled` from the setting, with the order number in `metadata`. The flow sends the payer back to the host's return address when it ends and when there is no way forward in it. The payer is redirected to the flow's `authorisation_url`, and only an `https` address on exactly the hosted page host of the configured environment (`pay.gocardless.com` live, `pay-sandbox.gocardless.com` sandbox) is ever returned to the host. The return address must be an absolute `https` address. The billing request id is the gateway order id. The billing request's `Idempotency-Key` is a digest of the order number, amount, currency, return address and fallback choice: a retry meets its own earlier billing request (GoCardless answers `409 idempotent_creation_conflict` naming it, and the plugin reads that billing request), and a changed request never gets an earlier one back. The flow takes no idempotency key. The language of the instruction is not sent. |
| Read the status | `GET /billing_requests/{id}`, then `GET /payments/{id}` | See "Payment states" below. A billing request GoCardless says does not exist (HTTP 404 with the error type `invalid_api_usage` and the reason `resource_not_found`) is `Declined`; any other 404, such as one from a proxy, is raised. It stays `Declined` unless the token of the other mode is saved and knows it: then the plugin raises a clear mode mismatch error, because the payment was made in the other mode. Every other refusal (401, 403, 422, 429) and an outage are raised, never read as a state, so the host asks again. |
| Refund | `GET` billing request, `GET` payment, then `POST /refunds` (and `GET /refunds?payment=` on a retry) | Full or partial, only for a `confirmed` or `paid_out` payment. See "Refunds" below. |
| Cancel | not supported | The plugin does not implement `IPaymentCancelPlugin`. |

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
| `failed` | `Declined` | The payment failed. A warning is logged, because the host may have credited it earlier. |
| `charged_back` | `Declined` | The money was taken back, so the payment is not paid. A warning is logged, because the host may have credited it earlier. |

The billing request comes first: `pending`, `ready_to_fulfil`, `fulfilling` and unknown statuses are `Pending` (the payment is not read), `cancelled` is `Declined`, and `fulfilled` names the payment that is then read.

A `Paid` answer carries the payment id as transaction id, the amount in minor units and the numeric currency, which the host compares with the invoice, and only when the answer checks out:
the billing request and the payment answered are the ones asked for, the currency is one the plugin knows (EUR or GBP) and the amount is a known positive number. Anything else that says `confirmed` or `paid_out`,
and an answer for another billing request or payment, is `Pending` and logs a warning, so it credits nothing. A fulfilled billing request that names no payment is `Pending` with a warning.

Status words are read by exact match with the snake case spelling GoCardless documents; a word with another case, a sign, spaces, a number or a list of words is unknown and so `Pending`.

GoCardless can still report `failed` for a payment it confirmed, when a bank sends its failure late. The host stops asking once a payment is paid, so a failure after that is not seen by this plugin; when the plugin is asked again and sees `failed` or `charged_back`, it logs a warning.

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
| `bank_debit_fallback` | boolean, default on | no | Whether a payer whose bank cannot do an instant bank payment may pay by bank debit. An empty value means on; any value other than `true` or `false` is refused. |

The token of the inactive mode may stay empty, but when it is saved the plugin uses it for one extra look at the other environment's host, to tell a payment made in the other mode from one that does not exist.
The sandbox host never receives the live token and the live host never receives the sandbox token. A token is trimmed before it is used.

## No webhook

The plugin has no webhook route, no capability and no external origin. The SDK gives a callback no way to settle a payment, so such an endpoint would only cost a call to GoCardless for every anonymous request and change nothing.
Payments settle through `GetStatusAsync`, which the host's reconciliation polls and which always reads GoCardless's own state.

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
- A payment request description of up to 100 characters is accepted.
- Instant bank payments reach `confirmed` (the status the plugin treats as collected) rather than stopping at `submitted`.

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
