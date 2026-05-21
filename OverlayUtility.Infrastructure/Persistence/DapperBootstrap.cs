using System.Data;
using System.Globalization;
using System.Text.Json;
using Dapper;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Persistence;

/// <summary>
/// One-time Dapper configuration: registers the type handlers that bridge Core domain types
/// (DateTimeOffset, WidgetPayload) to their SQLite storage shapes (Unix milliseconds, JSON).
/// Idempotent so it can be called from a DI registration extension at startup.
/// </summary>
public static class DapperBootstrap
{
    private static int _configured;

    public static void Configure()
    {
        if (Interlocked.Exchange(ref _configured, 1) != 0)
        {
            return;
        }

        SqlMapper.AddTypeHandler(new DateTimeOffsetHandler());
        SqlMapper.AddTypeHandler(new NullableDateTimeOffsetHandler());
        SqlMapper.AddTypeHandler(new TimeOnlyHandler());
        SqlMapper.AddTypeHandler(new NullableTimeOnlyHandler());
        SqlMapper.AddTypeHandler(new WidgetPayloadHandler());
    }

    /// <summary>
    /// JSON options shared between the WidgetPayload type handler and any other code that
    /// needs to round-trip the discriminated payload.
    /// </summary>
    public static JsonSerializerOptions PayloadJsonOptions { get; } = new()
    {
        WriteIndented = false,
    };

    private sealed class DateTimeOffsetHandler : SqlMapper.TypeHandler<DateTimeOffset>
    {
        public override void SetValue(IDbDataParameter parameter, DateTimeOffset value)
        {
            parameter.DbType = DbType.Int64;
            parameter.Value = value.ToUnixTimeMilliseconds();
        }

        public override DateTimeOffset Parse(object value)
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(Convert.ToInt64(value, CultureInfo.InvariantCulture));
        }
    }

    private sealed class NullableDateTimeOffsetHandler : SqlMapper.TypeHandler<DateTimeOffset?>
    {
        public override void SetValue(IDbDataParameter parameter, DateTimeOffset? value)
        {
            parameter.DbType = DbType.Int64;
            parameter.Value = value.HasValue ? value.Value.ToUnixTimeMilliseconds() : (object)DBNull.Value;
        }

        public override DateTimeOffset? Parse(object value)
        {
            return value is null or DBNull
                ? null
                : DateTimeOffset.FromUnixTimeMilliseconds(Convert.ToInt64(value, CultureInfo.InvariantCulture));
        }
    }

    private sealed class TimeOnlyHandler : SqlMapper.TypeHandler<TimeOnly>
    {
        public override void SetValue(IDbDataParameter parameter, TimeOnly value)
        {
            parameter.DbType = DbType.String;
            parameter.Value = value.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        }

        public override TimeOnly Parse(object value)
        {
            return TimeOnly.Parse((string)value, CultureInfo.InvariantCulture);
        }
    }

    private sealed class NullableTimeOnlyHandler : SqlMapper.TypeHandler<TimeOnly?>
    {
        public override void SetValue(IDbDataParameter parameter, TimeOnly? value)
        {
            parameter.DbType = DbType.String;
            parameter.Value = value.HasValue ? value.Value.ToString("HH:mm:ss", CultureInfo.InvariantCulture) : (object)DBNull.Value;
        }

        public override TimeOnly? Parse(object value)
        {
            return value is null or DBNull ? null : TimeOnly.Parse((string)value, CultureInfo.InvariantCulture);
        }
    }

    private sealed class WidgetPayloadHandler : SqlMapper.TypeHandler<WidgetPayload>
    {
        public override void SetValue(IDbDataParameter parameter, WidgetPayload? value)
        {
            parameter.DbType = DbType.String;
            parameter.Value = value is null
                ? DBNull.Value
                : JsonSerializer.Serialize(value, PayloadJsonOptions);
        }

        public override WidgetPayload Parse(object value)
        {
            if (value is null or DBNull)
            {
                return WidgetPayload.None;
            }

            try
            {
                return JsonSerializer.Deserialize<WidgetPayload>((string)value, PayloadJsonOptions)
                    ?? WidgetPayload.None;
            }
            catch (JsonException)
            {
                return WidgetPayload.None;
            }
        }
    }
}
