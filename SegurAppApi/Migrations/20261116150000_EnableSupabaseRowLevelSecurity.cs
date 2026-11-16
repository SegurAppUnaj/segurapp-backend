using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SegurAppApi.Data;

#nullable disable

namespace SegurAppApi.Migrations
{
    /// <summary>
    /// Protege las tablas frente a la clave anon pública de Supabase (que viaja en el frontend):
    /// activa RLS en todas las tablas y quita los permisos de anon/authenticated. Solo se permite
    /// que un usuario autenticado (token emitido por /api/realtime/token) lea sus propias alertas,
    /// que es lo que necesita Supabase Realtime. El backend se conecta como dueño de las tablas,
    /// por lo que RLS no lo afecta. Las partes propias de Supabase se omiten en un PostgreSQL local.
    /// </summary>
    [DbContext(typeof(SegurAppDbContext))]
    [Migration("20261116150000_EnableSupabaseRowLevelSecurity")]
    public partial class EnableSupabaseRowLevelSecurity : Migration
    {
        private const string Tables =
            "'Users','EmergencyContacts','Keywords','AlertHistories','DeviceTokens','PasswordResetTokens','SafeZones','__EFMigrationsHistory'";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($$"""
                DO $$
                DECLARE
                    t text;
                BEGIN
                    FOREACH t IN ARRAY ARRAY[{{Tables}}] LOOP
                        EXECUTE format('ALTER TABLE public.%I ENABLE ROW LEVEL SECURITY', t);
                        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'anon') THEN
                            EXECUTE format('REVOKE ALL ON public.%I FROM anon', t);
                        END IF;
                        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'authenticated') THEN
                            EXECUTE format('REVOKE ALL ON public.%I FROM authenticated', t);
                        END IF;
                    END LOOP;

                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'authenticated')
                       AND to_regprocedure('auth.jwt()') IS NOT NULL
                    THEN
                        EXECUTE 'GRANT SELECT ON public."AlertHistories" TO authenticated';
                        EXECUTE 'DROP POLICY IF EXISTS "alert_histories_select_own" ON public."AlertHistories"';
                        EXECUTE 'CREATE POLICY "alert_histories_select_own" ON public."AlertHistories"
                                 FOR SELECT TO authenticated
                                 USING ("UserId"::text = (auth.jwt() ->> ''sub''))';
                    END IF;

                    IF EXISTS (SELECT 1 FROM pg_publication WHERE pubname = 'supabase_realtime')
                       AND NOT EXISTS (
                           SELECT 1 FROM pg_publication_tables
                           WHERE pubname = 'supabase_realtime' AND schemaname = 'public' AND tablename = 'AlertHistories')
                    THEN
                        EXECUTE 'ALTER PUBLICATION supabase_realtime ADD TABLE public."AlertHistories"';
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($$"""
                DO $$
                DECLARE
                    t text;
                BEGIN
                    EXECUTE 'DROP POLICY IF EXISTS "alert_histories_select_own" ON public."AlertHistories"';
                    FOREACH t IN ARRAY ARRAY[{{Tables}}] LOOP
                        EXECUTE format('ALTER TABLE public.%I DISABLE ROW LEVEL SECURITY', t);
                    END LOOP;
                END $$;
                """);
        }
    }
}
