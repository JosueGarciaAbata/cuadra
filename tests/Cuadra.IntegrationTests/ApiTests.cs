using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Cuadra.IntegrationTests;

public class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Cuadra.Test.2026";
    private const string AppPassword = "app-password-123";
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string AppConnection => new NpgsqlConnectionStringBuilder(_db.GetConnectionString())
        { Username = "cuadra_app", Password = AppPassword }.ConnectionString;

    public Task InitializeAsync() => _db.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _db.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Owner", _db.GetConnectionString());
        builder.UseSetting("ConnectionStrings:App", AppConnection);
        builder.UseSetting("APP_DB_PASSWORD", AppPassword);
        builder.UseSetting("DEMO_PASSWORD", Password);
        builder.UseSetting("JWT_KEY", new string('k', 48));
        builder.UseSetting("OPENAI_API_KEY", "");
        builder.UseSetting("AGENT_AUTO", "false");
    }

    public async Task<HttpClient> LoginAsync(string email)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("token").GetString());
        return client;
    }
}

public class ApiTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task A_merchant_never_sees_another_merchants_orders()
    {
        var north = await api.LoginAsync("admin@norte.demo");
        var south = await api.LoginAsync("admin@sur.demo");
        var northOrders = await north.GetFromJsonAsync<JsonElement>("/api/orders?pageSize=1");
        var southOrders = await south.GetFromJsonAsync<JsonElement>("/api/orders?pageSize=1");

        Assert.Equal(720, northOrders.GetProperty("total").GetInt32());
        Assert.Equal(90, southOrders.GetProperty("total").GetInt32());

        var foreignId = northOrders.GetProperty("items")[0].GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NotFound, (await south.GetAsync($"/api/orders/{foreignId}")).StatusCode);
    }

    [Fact]
    public async Task Database_blocks_rows_even_without_an_application_filter()
    {
        _ = api.Server;
        await using var connection = new NpgsqlConnection(api.AppConnection);
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand("select count(*) from orders", connection);
        Assert.Equal(0L, await command.ExecuteScalarAsync());

        command.CommandText = "delete from audit_entries";
        var denied = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, denied.SqlState);
    }

    [Fact]
    public async Task Reconciliation_adds_up_to_the_money_in_the_bank()
    {
        var client = await api.LoginAsync("admin@norte.demo");
        var r = (await client.GetFromJsonAsync<JsonElement>("/api/dashboard")).GetProperty("reconciliation");
        decimal Value(string name) => r.GetProperty(name).GetDecimal();

        Assert.Equal(Value("received"),
            Value("sold") - Value("missing") - Value("shortfall") + Value("duplicates") + Value("unknown"));
    }

    [Fact]
    public async Task Auditor_is_read_only()
    {
        var client = await api.LoginAsync("auditor@norte.demo");
        var response = await client.PostAsJsonAsync("/api/orders", new { customer = "X", amount = 1, channel = "Banco A" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task The_same_statement_cannot_be_imported_twice()
    {
        var client = await api.LoginAsync("analista@sur.demo");
        async Task<HttpResponseMessage> Upload()
        {
            var form = new MultipartFormDataContent
            {
                { new StringContent("fecha,descripcion,monto\n1,PRUEBA UNO,12.34\n1,MALA,-5"), "file", "estado.csv" },
                { new StringContent("Banco A"), "channel" }
            };
            return await client.PostAsync("/api/imports", form);
        }

        var first = await Upload();
        first.EnsureSuccessStatusCode();
        var result = await first.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, result.GetProperty("invalid").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, (await Upload()).StatusCode);
    }
}
