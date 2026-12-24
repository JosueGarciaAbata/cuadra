using System.Data.Common;
using Cuadra.Application;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cuadra.Infrastructure.Persistence;

/// <summary>Who the current request (or background job) works for.</summary>
public class TenantContext : ICurrentUser
{
    public int MerchantId { get; set; }
    public string Name { get; set; } = "Sistema";
    public string LoginEmail { get; set; } = "";
}

/// <summary>Tells PostgreSQL the current merchant on every connection, so row level security can filter.</summary>
public class TenantConnectionInterceptor(TenantContext tenant) : DbConnectionInterceptor
{
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = Command(connection);
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await using var command = Command(connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private DbCommand Command(DbConnection connection)
    {
        var command = connection.CreateCommand();
        command.CommandText = "select set_config('app.merchant_id', @merchant, false), set_config('app.login_email', @email, false)";
        Add(command, "merchant", tenant.MerchantId == 0 ? "" : tenant.MerchantId.ToString());
        Add(command, "email", tenant.LoginEmail);
        return command;
    }

    private static void Add(DbCommand command, string name, string value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
