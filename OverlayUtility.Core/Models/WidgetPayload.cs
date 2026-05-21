using System.Text.Json.Serialization;

namespace OverlayUtility.Core.Models;

/// <summary>
/// Strongly-typed, kind-specific configuration blob for a widget. Replaces the earlier
/// <c>SymbolOrTarget</c>/<c>ProviderKey</c> stringly-typed pair. Persisted as JSON with a
/// <c>kind</c> discriminator so the shape of each widget's settings is explicit.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(EmptyWidgetPayload), "empty")]
[JsonDerivedType(typeof(InternetWidgetPayload), "internet")]
[JsonDerivedType(typeof(MarketWidgetPayload), "market")]
[JsonDerivedType(typeof(LaunchActionWidgetPayload), "launch_action")]
public abstract record WidgetPayload
{
    /// <summary>
    /// A shared instance for widgets that do not need any configuration (clock, CPU, RAM,
    /// system health, AI chat).
    /// </summary>
    public static WidgetPayload None { get; } = new EmptyWidgetPayload();
}

/// <summary>
/// Placeholder payload for widgets that do not carry kind-specific configuration.
/// </summary>
public sealed record EmptyWidgetPayload : WidgetPayload;

/// <summary>
/// Configuration for the internet health widget.
/// </summary>
/// <param name="Target">Absolute URL to probe. Blank means fall back to the service default.</param>
public sealed record InternetWidgetPayload(string Target) : WidgetPayload;

/// <summary>
/// Configuration for FX, gold, stock, and crypto market widgets.
/// </summary>
/// <param name="Symbol">Provider-specific symbol (e.g. <c>USD:EGP</c>, <c>bitcoin:usd</c>, <c>aapl.us</c>).</param>
/// <param name="QuoteCurrency">The currency the quote is denominated in (e.g. <c>EGP</c>, <c>USD</c>).</param>
/// <param name="ProviderKey">Optional hint used to resolve a specific market data provider.</param>
public sealed record MarketWidgetPayload(
    string Symbol,
    string QuoteCurrency,
    string? ProviderKey) : WidgetPayload;

/// <summary>
/// Configuration for a widget that runs a configured launch action.
/// </summary>
/// <param name="ActionId">Identifier of the launch action to execute.</param>
public sealed record LaunchActionWidgetPayload(string ActionId) : WidgetPayload;
