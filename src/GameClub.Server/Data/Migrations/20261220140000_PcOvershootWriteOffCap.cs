using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameClub.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class PcOvershootWriteOffCap : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "PcOvershootWriteOffCapToman",
                table: "branch_member_settings",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<bool>(
                name: "PcOvershootWriteOffEnabled",
                table: "branch_member_settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PcOvershootWriteOffCapToman",
                table: "branch_member_settings");

            migrationBuilder.DropColumn(
                name: "PcOvershootWriteOffEnabled",
                table: "branch_member_settings");
        }
    }
}
