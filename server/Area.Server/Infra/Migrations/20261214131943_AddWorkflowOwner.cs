using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Area.Server.Infra.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkflowOwner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Workflows created before this migration belong to nobody and cannot be given an owner:
            // they only exist in development databases, so they go (with their nodes, events and runs).
            migrationBuilder.Sql("DELETE FROM workflows;");

            migrationBuilder.AddColumn<Guid>(
                name: "user_id",
                table: "workflows",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "ix_workflows_user_id",
                table: "workflows",
                column: "user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_workflows_users_user_id",
                table: "workflows",
                column: "user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_workflows_users_user_id",
                table: "workflows");

            migrationBuilder.DropIndex(
                name: "ix_workflows_user_id",
                table: "workflows");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "workflows");
        }
    }
}
