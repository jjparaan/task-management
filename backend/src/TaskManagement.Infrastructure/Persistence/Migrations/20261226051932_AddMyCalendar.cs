using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMyCalendar : Migration
    {
        private static string RenameSettings(string from, string to) =>
            string.Join("\n", new[] { "members_per_day", "fairness_months", "leave_lowers_share", "max_months_ahead" }.Select(name =>
                $"UPDATE \"SystemSettings\" SET \"Name\" = '{to}{name}', \"NormalizedName\" = '{(to + name).ToUpperInvariant()}' WHERE \"NormalizedName\" = '{(from + name).ToUpperInvariant()}';"));

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The module is called Scheduler now, so its settings are too. Their values stay.
            migrationBuilder.Sql(RenameSettings("calendar_", "scheduler_"));

            migrationBuilder.CreateTable(
                name: "CalendarEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    Kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Details = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    DaysBefore = table.Column<int>(type: "integer", nullable: false),
                    Repeat = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Until = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CalendarEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CalendarEntries_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CalendarEntrySkips",
                columns: table => new
                {
                    EntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CalendarEntrySkips", x => new { x.EntryId, x.Date });
                    table.ForeignKey(
                        name: "FK_CalendarEntrySkips_CalendarEntries_EntryId",
                        column: x => x.EntryId,
                        principalTable: "CalendarEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReminderReads",
                columns: table => new
                {
                    EntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReminderReads", x => new { x.EntryId, x.Date });
                    table.ForeignKey(
                        name: "FK_ReminderReads_CalendarEntries_EntryId",
                        column: x => x.EntryId,
                        principalTable: "CalendarEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CalendarEntries_UserId_Date",
                table: "CalendarEntries",
                columns: new[] { "UserId", "Date" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RenameSettings("scheduler_", "calendar_"));

            migrationBuilder.DropTable(
                name: "CalendarEntrySkips");

            migrationBuilder.DropTable(
                name: "ReminderReads");

            migrationBuilder.DropTable(
                name: "CalendarEntries");
        }
    }
}
