using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LabDesk.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Kh01BusinessTableNamesAndTicketIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Machines_Labs_LabId",
                table: "Machines");

            migrationBuilder.DropForeignKey(
                name: "FK_TicketComments_Tickets_TicketId",
                table: "TicketComments");

            migrationBuilder.DropForeignKey(
                name: "FK_TicketHistories_Tickets_TicketId",
                table: "TicketHistories");

            migrationBuilder.DropForeignKey(
                name: "FK_Tickets_Machines_MachineId",
                table: "Tickets");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Tickets",
                table: "Tickets");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Machines",
                table: "Machines");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Labs",
                table: "Labs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TicketHistories",
                table: "TicketHistories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RefreshTokens",
                table: "RefreshTokens");

            migrationBuilder.RenameTable(
                name: "Tickets",
                newName: "tickets");

            migrationBuilder.RenameTable(
                name: "Machines",
                newName: "machines");

            migrationBuilder.RenameTable(
                name: "Labs",
                newName: "labs");

            migrationBuilder.RenameTable(
                name: "TicketHistories",
                newName: "ticket_histories");

            migrationBuilder.RenameTable(
                name: "RefreshTokens",
                newName: "refresh_tokens");

            migrationBuilder.RenameIndex(
                name: "IX_Tickets_Status",
                table: "tickets",
                newName: "IX_tickets_Status");

            migrationBuilder.RenameIndex(
                name: "IX_Tickets_ReporterId",
                table: "tickets",
                newName: "IX_tickets_ReporterId");

            migrationBuilder.RenameIndex(
                name: "IX_Tickets_MachineId",
                table: "tickets",
                newName: "IX_tickets_MachineId");

            migrationBuilder.RenameIndex(
                name: "IX_Tickets_Code",
                table: "tickets",
                newName: "IX_tickets_Code");

            migrationBuilder.RenameIndex(
                name: "IX_Tickets_AssigneeId",
                table: "tickets",
                newName: "IX_tickets_AssigneeId");

            migrationBuilder.RenameIndex(
                name: "IX_Machines_LabId",
                table: "machines",
                newName: "IX_machines_LabId");

            migrationBuilder.RenameIndex(
                name: "IX_Machines_Code",
                table: "machines",
                newName: "IX_machines_Code");

            migrationBuilder.RenameIndex(
                name: "IX_Labs_Name",
                table: "labs",
                newName: "IX_labs_Name");

            migrationBuilder.RenameIndex(
                name: "IX_TicketHistories_TicketId",
                table: "ticket_histories",
                newName: "IX_ticket_histories_TicketId");

            migrationBuilder.RenameIndex(
                name: "IX_RefreshTokens_UserId",
                table: "refresh_tokens",
                newName: "IX_refresh_tokens_UserId");

            migrationBuilder.RenameIndex(
                name: "IX_RefreshTokens_TokenHash",
                table: "refresh_tokens",
                newName: "IX_refresh_tokens_TokenHash");

            migrationBuilder.AddPrimaryKey(
                name: "PK_tickets",
                table: "tickets",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_machines",
                table: "machines",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_labs",
                table: "labs",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ticket_histories",
                table: "ticket_histories",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_refresh_tokens",
                table: "refresh_tokens",
                column: "Id");

            migrationBuilder.CreateIndex(
                name: "IX_tickets_MachineId_Category",
                table: "tickets",
                columns: new[] { "MachineId", "Category" },
                unique: true,
                filter: "\"Status\" IN ('New', 'Assigned', 'InProgress')");

            migrationBuilder.CreateIndex(
                name: "IX_tickets_Status_DueAtUtc",
                table: "tickets",
                columns: new[] { "Status", "DueAtUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_machines_labs_LabId",
                table: "machines",
                column: "LabId",
                principalTable: "labs",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ticket_histories_tickets_TicketId",
                table: "ticket_histories",
                column: "TicketId",
                principalTable: "tickets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TicketComments_tickets_TicketId",
                table: "TicketComments",
                column: "TicketId",
                principalTable: "tickets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_tickets_machines_MachineId",
                table: "tickets",
                column: "MachineId",
                principalTable: "machines",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_machines_labs_LabId",
                table: "machines");

            migrationBuilder.DropForeignKey(
                name: "FK_ticket_histories_tickets_TicketId",
                table: "ticket_histories");

            migrationBuilder.DropForeignKey(
                name: "FK_TicketComments_tickets_TicketId",
                table: "TicketComments");

            migrationBuilder.DropForeignKey(
                name: "FK_tickets_machines_MachineId",
                table: "tickets");

            migrationBuilder.DropPrimaryKey(
                name: "PK_tickets",
                table: "tickets");

            migrationBuilder.DropIndex(
                name: "IX_tickets_MachineId_Category",
                table: "tickets");

            migrationBuilder.DropIndex(
                name: "IX_tickets_Status_DueAtUtc",
                table: "tickets");

            migrationBuilder.DropPrimaryKey(
                name: "PK_machines",
                table: "machines");

            migrationBuilder.DropPrimaryKey(
                name: "PK_labs",
                table: "labs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ticket_histories",
                table: "ticket_histories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_refresh_tokens",
                table: "refresh_tokens");

            migrationBuilder.RenameTable(
                name: "tickets",
                newName: "Tickets");

            migrationBuilder.RenameTable(
                name: "machines",
                newName: "Machines");

            migrationBuilder.RenameTable(
                name: "labs",
                newName: "Labs");

            migrationBuilder.RenameTable(
                name: "ticket_histories",
                newName: "TicketHistories");

            migrationBuilder.RenameTable(
                name: "refresh_tokens",
                newName: "RefreshTokens");

            migrationBuilder.RenameIndex(
                name: "IX_tickets_Status",
                table: "Tickets",
                newName: "IX_Tickets_Status");

            migrationBuilder.RenameIndex(
                name: "IX_tickets_ReporterId",
                table: "Tickets",
                newName: "IX_Tickets_ReporterId");

            migrationBuilder.RenameIndex(
                name: "IX_tickets_MachineId",
                table: "Tickets",
                newName: "IX_Tickets_MachineId");

            migrationBuilder.RenameIndex(
                name: "IX_tickets_Code",
                table: "Tickets",
                newName: "IX_Tickets_Code");

            migrationBuilder.RenameIndex(
                name: "IX_tickets_AssigneeId",
                table: "Tickets",
                newName: "IX_Tickets_AssigneeId");

            migrationBuilder.RenameIndex(
                name: "IX_machines_LabId",
                table: "Machines",
                newName: "IX_Machines_LabId");

            migrationBuilder.RenameIndex(
                name: "IX_machines_Code",
                table: "Machines",
                newName: "IX_Machines_Code");

            migrationBuilder.RenameIndex(
                name: "IX_labs_Name",
                table: "Labs",
                newName: "IX_Labs_Name");

            migrationBuilder.RenameIndex(
                name: "IX_ticket_histories_TicketId",
                table: "TicketHistories",
                newName: "IX_TicketHistories_TicketId");

            migrationBuilder.RenameIndex(
                name: "IX_refresh_tokens_UserId",
                table: "RefreshTokens",
                newName: "IX_RefreshTokens_UserId");

            migrationBuilder.RenameIndex(
                name: "IX_refresh_tokens_TokenHash",
                table: "RefreshTokens",
                newName: "IX_RefreshTokens_TokenHash");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Tickets",
                table: "Tickets",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Machines",
                table: "Machines",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Labs",
                table: "Labs",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TicketHistories",
                table: "TicketHistories",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RefreshTokens",
                table: "RefreshTokens",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Machines_Labs_LabId",
                table: "Machines",
                column: "LabId",
                principalTable: "Labs",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TicketComments_Tickets_TicketId",
                table: "TicketComments",
                column: "TicketId",
                principalTable: "Tickets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TicketHistories_Tickets_TicketId",
                table: "TicketHistories",
                column: "TicketId",
                principalTable: "Tickets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Tickets_Machines_MachineId",
                table: "Tickets",
                column: "MachineId",
                principalTable: "Machines",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
