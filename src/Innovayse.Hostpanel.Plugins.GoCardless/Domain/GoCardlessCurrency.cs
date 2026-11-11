namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>One currency a GoCardless billing request payment can be made in.</summary>
/// <param name="Alpha">The alphabetic ISO 4217 code GoCardless uses, for example <c>EUR</c>.</param>
/// <param name="Numeric">The ISO 4217 numeric code the host uses, for example <c>978</c>.</param>
internal sealed record GoCardlessCurrency(string Alpha, string Numeric);
