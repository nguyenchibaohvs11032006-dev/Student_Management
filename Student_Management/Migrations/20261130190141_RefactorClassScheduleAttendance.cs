using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Student_Management.Migrations
{
    /// <inheritdoc />
    public partial class RefactorClassScheduleAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CourseId",
                table: "ClassSchedules",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LecturerId",
                table: "ClassSchedules",
                type: "int",
                nullable: true);

            migrationBuilder.Sql(@"
                UPDATE schedules
                SET CourseId = classrooms.CourseId,
                    LecturerId = classrooms.LecturerId
                FROM ClassSchedules schedules
                INNER JOIN Classrooms classrooms ON classrooms.Id = schedules.ClassroomId;");

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT 1 FROM ClassSchedules WHERE CourseId IS NULL)
                    THROW 51000, 'Existing class schedules cannot be migrated because their classroom has no course.', 1;");

            migrationBuilder.DropForeignKey(
                name: "FK_Classrooms_Courses_CourseId",
                table: "Classrooms");

            migrationBuilder.DropForeignKey(
                name: "FK_Classrooms_Lecturers_LecturerId",
                table: "Classrooms");

            migrationBuilder.DropIndex(
                name: "IX_Classrooms_CourseId",
                table: "Classrooms");

            migrationBuilder.DropIndex(
                name: "IX_Classrooms_LecturerId",
                table: "Classrooms");

            migrationBuilder.DropColumn(
                name: "CourseId",
                table: "Classrooms");

            migrationBuilder.DropColumn(
                name: "LecturerId",
                table: "Classrooms");

            migrationBuilder.DropColumn(
                name: "AbsencePercent",
                table: "ClassEnrollments");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "ClassEnrollments");

            migrationBuilder.DropColumn(
                name: "TotalAbsentPeriods",
                table: "ClassEnrollments");

            migrationBuilder.AlterColumn<int>(
                name: "CourseId",
                table: "ClassSchedules",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassSchedules_CourseId",
                table: "ClassSchedules",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassSchedules_LecturerId",
                table: "ClassSchedules",
                column: "LecturerId");

            migrationBuilder.AddForeignKey(
                name: "FK_ClassSchedules_Courses_CourseId",
                table: "ClassSchedules",
                column: "CourseId",
                principalTable: "Courses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ClassSchedules_Lecturers_LecturerId",
                table: "ClassSchedules",
                column: "LecturerId",
                principalTable: "Lecturers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ClassSchedules_Courses_CourseId",
                table: "ClassSchedules");

            migrationBuilder.DropForeignKey(
                name: "FK_ClassSchedules_Lecturers_LecturerId",
                table: "ClassSchedules");

            migrationBuilder.DropIndex(
                name: "IX_ClassSchedules_CourseId",
                table: "ClassSchedules");

            migrationBuilder.DropIndex(
                name: "IX_ClassSchedules_LecturerId",
                table: "ClassSchedules");

            migrationBuilder.DropColumn(
                name: "CourseId",
                table: "ClassSchedules");

            migrationBuilder.DropColumn(
                name: "LecturerId",
                table: "ClassSchedules");

            migrationBuilder.AddColumn<int>(
                name: "CourseId",
                table: "Classrooms",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "LecturerId",
                table: "Classrooms",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "AbsencePercent",
                table: "ClassEnrollments",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "ClassEnrollments",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "TotalAbsentPeriods",
                table: "ClassEnrollments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Classrooms_CourseId",
                table: "Classrooms",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_Classrooms_LecturerId",
                table: "Classrooms",
                column: "LecturerId");

            migrationBuilder.AddForeignKey(
                name: "FK_Classrooms_Courses_CourseId",
                table: "Classrooms",
                column: "CourseId",
                principalTable: "Courses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Classrooms_Lecturers_LecturerId",
                table: "Classrooms",
                column: "LecturerId",
                principalTable: "Lecturers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
