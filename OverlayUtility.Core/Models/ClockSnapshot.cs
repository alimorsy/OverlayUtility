namespace OverlayUtility.Core.Models;

// ClockSnapshot is a plain immutable record. It deliberately does NOT expose a static Now()
// factory — that was a testability hazard because any caller could bypass the injected
// IClockSource / TimeProvider and silently read DateTimeOffset.Now. Always construct via
// the injected clock source so tests can pin time.
public sealed record ClockSnapshot(DateTimeOffset Timestamp);
