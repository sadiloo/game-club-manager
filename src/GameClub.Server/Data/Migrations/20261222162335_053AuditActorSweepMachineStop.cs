using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameClub.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class _053AuditActorSweepMachineStop : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // IF NOT EXISTS: down-level migration tests may add a nullable shim so the
            // current model can insert audit rows before this migration is applied.
            migrationBuilder.Sql(
                """
                ALTER TABLE audit_log
                ADD COLUMN IF NOT EXISTS "ActorKind" character varying(32) NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                ALTER TABLE audit_log
                DROP COLUMN IF EXISTS "ActorKind";
                """);
        }
    }
}
