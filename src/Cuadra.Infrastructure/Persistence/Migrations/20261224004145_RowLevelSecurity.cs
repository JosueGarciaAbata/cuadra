using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cuadra.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RowLevelSecurity : Migration
    {
        private static readonly string[] Tenant =
            ["users", "channels", "orders", "bank_lines", "allocations", "notes", "proposals", "import_batches", "matching_rules", "audit_entries"];
        private const string Current = "nullif(current_setting('app.merchant_id', true), '')::int";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The API connects as cuadra_app: not owner, not superuser, so the policies below always apply.
            migrationBuilder.Sql("""
                do $$ begin
                  if not exists (select from pg_roles where rolname = 'cuadra_app') then create role cuadra_app nologin; end if;
                end $$;
                grant usage on schema public to cuadra_app;
                grant select, insert, update, delete on all tables in schema public to cuadra_app;
                grant usage, select on all sequences in schema public to cuadra_app;
                revoke all on "__EFMigrationsHistory" from cuadra_app;
                -- the audit trail is append only
                revoke update, delete on audit_entries from cuadra_app;
                """);

            foreach (var table in Tenant)
                migrationBuilder.Sql($"""
                    alter table {table} enable row level security;
                    create policy tenant_isolation on {table} using (merchant_id = {Current}) with check (merchant_id = {Current});
                    """);

            migrationBuilder.Sql($"""
                alter table merchants enable row level security;
                create policy tenant_isolation on merchants using (id = {Current});
                -- login needs to read one user before the merchant is known
                create policy login_lookup on users for select using (email = current_setting('app.login_email', true));
                -- the background agent needs the list of merchants, and nothing else
                create function merchant_ids() returns setof int language sql security definer set search_path = public
                  as 'select id from merchants order by id';
                revoke all on function merchant_ids() from public;
                grant execute on function merchant_ids() to cuadra_app;
                -- ALTER ROLE takes no parameters, format(%L) quotes the value safely; only the owner may call this
                create function set_app_password(p text) returns void language plpgsql
                  as $f$ begin execute format('alter role cuadra_app login password %L', p); end $f$;
                revoke all on function set_app_password(text) from public;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("drop function if exists merchant_ids(); drop function if exists set_app_password(text); drop policy if exists login_lookup on users;");
            foreach (var table in Tenant.Append("merchants"))
                migrationBuilder.Sql($"drop policy if exists tenant_isolation on {table}; alter table {table} disable row level security;");
        }
    }
}
