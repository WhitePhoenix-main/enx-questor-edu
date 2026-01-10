using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UpdateFieldsInCourses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CourseEnrollments_Courses_CourseId",
                schema: "public",
                table: "CourseEnrollments");

            migrationBuilder.DropIndex(
                name: "IX_CourseEnrollments_CourseId",
                schema: "public",
                table: "CourseEnrollments");

            migrationBuilder.DropIndex(
                name: "IX_CourseEnrollments_CourseId_UserId",
                schema: "public",
                table: "CourseEnrollments");

            migrationBuilder.DropIndex(
                name: "IX_CourseEnrollments_UserId",
                schema: "public",
                table: "CourseEnrollments");

            migrationBuilder.AlterColumn<string>(
                name: "Bio",
                schema: "public",
                table: "UserProfiles",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AlterColumn<string>(
                name: "AvatarUrl",
                schema: "public",
                table: "UserProfiles",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CourseOrder",
                schema: "public",
                table: "Scenarios",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PassThresholdPercent",
                schema: "public",
                table: "Scenarios",
                type: "integer",
                nullable: false,
                defaultValue: 80);

            migrationBuilder.AddColumn<int>(
                name: "VariantKind",
                schema: "public",
                table: "Scenarios",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "VariantOfScenarioId",
                schema: "public",
                table: "Scenarios",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CompletedAt",
                schema: "public",
                table: "CourseEnrollments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CourseCertificates",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    CourseId = table.Column<Guid>(type: "uuid", nullable: false),
                    CertificateNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IssuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseCertificates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CourseMaterials",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CourseId = table.Column<Guid>(type: "uuid", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    Url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Content = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: true),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseMaterials", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CourseMaterials_Courses_CourseId",
                        column: x => x.CourseId,
                        principalSchema: "public",
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserProgress",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Experience = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserProgress", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Scenarios_CourseId_CourseOrder",
                schema: "public",
                table: "Scenarios",
                columns: new[] { "CourseId", "CourseOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_Scenarios_VariantOfScenarioId",
                schema: "public",
                table: "Scenarios",
                column: "VariantOfScenarioId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseEnrollments_UserId_CourseId",
                schema: "public",
                table: "CourseEnrollments",
                columns: new[] { "UserId", "CourseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CourseCertificates_UserId_CourseId",
                schema: "public",
                table: "CourseCertificates",
                columns: new[] { "UserId", "CourseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CourseMaterials_CourseId",
                schema: "public",
                table: "CourseMaterials",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseMaterials_CourseId_SortOrder",
                schema: "public",
                table: "CourseMaterials",
                columns: new[] { "CourseId", "SortOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserProgress_UserId",
                schema: "public",
                table: "UserProgress",
                column: "UserId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Scenarios_Scenarios_VariantOfScenarioId",
                schema: "public",
                table: "Scenarios",
                column: "VariantOfScenarioId",
                principalSchema: "public",
                principalTable: "Scenarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Scenarios_Scenarios_VariantOfScenarioId",
                schema: "public",
                table: "Scenarios");

            migrationBuilder.DropTable(
                name: "CourseCertificates",
                schema: "public");

            migrationBuilder.DropTable(
                name: "CourseMaterials",
                schema: "public");

            migrationBuilder.DropTable(
                name: "UserProgress",
                schema: "public");

            migrationBuilder.DropIndex(
                name: "IX_Scenarios_CourseId_CourseOrder",
                schema: "public",
                table: "Scenarios");

            migrationBuilder.DropIndex(
                name: "IX_Scenarios_VariantOfScenarioId",
                schema: "public",
                table: "Scenarios");

            migrationBuilder.DropIndex(
                name: "IX_CourseEnrollments_UserId_CourseId",
                schema: "public",
                table: "CourseEnrollments");

            migrationBuilder.DropColumn(
                name: "CourseOrder",
                schema: "public",
                table: "Scenarios");

            migrationBuilder.DropColumn(
                name: "PassThresholdPercent",
                schema: "public",
                table: "Scenarios");

            migrationBuilder.DropColumn(
                name: "VariantKind",
                schema: "public",
                table: "Scenarios");

            migrationBuilder.DropColumn(
                name: "VariantOfScenarioId",
                schema: "public",
                table: "Scenarios");

            migrationBuilder.DropColumn(
                name: "CompletedAt",
                schema: "public",
                table: "CourseEnrollments");

            migrationBuilder.AlterColumn<string>(
                name: "Bio",
                schema: "public",
                table: "UserProfiles",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "AvatarUrl",
                schema: "public",
                table: "UserProfiles",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CourseEnrollments_CourseId",
                schema: "public",
                table: "CourseEnrollments",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseEnrollments_CourseId_UserId",
                schema: "public",
                table: "CourseEnrollments",
                columns: new[] { "CourseId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CourseEnrollments_UserId",
                schema: "public",
                table: "CourseEnrollments",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_CourseEnrollments_Courses_CourseId",
                schema: "public",
                table: "CourseEnrollments",
                column: "CourseId",
                principalSchema: "public",
                principalTable: "Courses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
