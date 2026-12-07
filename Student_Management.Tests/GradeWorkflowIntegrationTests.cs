using System.Net;
using Student_Management.Models;

namespace Student_Management.Tests;

public sealed class GradeWorkflowIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public GradeWorkflowIntegrationTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Student_can_view_only_own_subject_grades()
    {
        var user = await _factory.EnsureUserAsync(Unique("grade-student"), Unique("grade-student") + "@student.edu.vn");
        var otherUser = await _factory.EnsureUserAsync(Unique("other-grade-student"), Unique("other-grade-student") + "@student.edu.vn");
        var student = new Student { StudentCode = Unique("SV"), FullName = "Grade Student", Email = user.Email!, UserId = user.Id };
        var otherStudent = new Student { StudentCode = Unique("SV"), FullName = "Other Student", Email = otherUser.Email!, UserId = otherUser.Id };
        var lecturer = new Lecturer { LecturerCode = Unique("GV"), FullName = "Grade Lecturer", Email = Unique("grade-lecturer") + "@student.edu.vn" };
        await _factory.SeedAsync(student, otherStudent, lecturer);
        var course = new Course { CourseCode = Unique("C"), CourseName = "Grade Course", Credits = 3, LecturerId = lecturer.Id };
        var otherCourse = new Course { CourseCode = Unique("C"), CourseName = "Other Course", Credits = 3, LecturerId = lecturer.Id };
        var classroom = new Classroom { ClassCode = Unique("CLS") };
        var otherClassroom = new Classroom { ClassCode = Unique("CLS") };
        await _factory.SeedAsync(course, otherCourse, classroom, otherClassroom);
        await _factory.SeedAsync(
            new StudentGrade { StudentId = student.Id, CourseId = course.Id, ClassroomId = classroom.Id, Result = GradeResult.Merit },
            new StudentGrade { StudentId = otherStudent.Id, CourseId = otherCourse.Id, ClassroomId = otherClassroom.Id, Result = GradeResult.Distinction });

        using var client = _factory.CreateClientAs("Student", user.Id, user.Email);
        var response = await client.GetAsync("/Grades");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Grade Course", html);
        Assert.DoesNotContain("Other Course", html);
    }

    [Fact]
    public async Task Lecturer_can_create_grade_for_owned_course_and_audit_is_saved()
    {
        var user = await _factory.EnsureUserAsync(Unique("grade-lecturer"), Unique("grade-lecturer") + "@student.edu.vn");
        var lecturer = new Lecturer { LecturerCode = Unique("GV"), FullName = "Managing Lecturer", Email = user.Email!, UserId = user.Id };
        var student = new Student { StudentCode = Unique("SV"), FullName = "Managed Student", Email = Unique("managed-student") + "@student.edu.vn" };
        await _factory.SeedAsync(lecturer, student);
        var course = new Course { CourseCode = Unique("C"), CourseName = "Owned Course", Credits = 3, LecturerId = lecturer.Id };
        var classroom = new Classroom { ClassCode = Unique("CLS") };
        await _factory.SeedAsync(course, classroom);
        await _factory.SeedAsync(new ClassEnrollment { StudentId = student.Id, ClassroomId = classroom.Id });

        using var client = _factory.CreateClientAs("Lecturer", user.Id, user.Email);
        var token = await client.GetAntiForgeryTokenAsync("/Grades/Create?studentId=" + student.Id + "&courseId=" + course.Id + "&classroomId=" + classroom.Id);
        var response = await client.PostFormAsync("/Grades/Create", token,
            ("StudentId", student.Id.ToString()),
            ("CourseId", course.Id.ToString()),
            ("ClassroomId", classroom.Id.ToString()),
            ("Result", GradeResult.Distinction.ToString()),
            ("Feedback", "Excellent work"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var grade = await _factory.FindAsync(db => db.StudentGrades.Where(item => item.StudentId == student.Id && item.CourseId == course.Id && item.ClassroomId == classroom.Id));
        Assert.NotNull(grade);
        Assert.Equal(GradeResult.Distinction, grade?.Result);
        Assert.Equal(user.Id, grade?.UpdatedByUserId);
        Assert.Equal("Excellent work", grade?.Feedback);
    }

    [Fact]
    public async Task Lecturer_cannot_edit_locked_grade_but_admin_can_unlock_and_update_it()
    {
        var lecturerUser = await _factory.EnsureUserAsync(Unique("locked-lecturer"), Unique("locked-lecturer") + "@student.edu.vn");
        var adminUser = await _factory.EnsureUserAsync(Unique("locked-admin"), Unique("locked-admin") + "@student.edu.vn");
        var lecturer = new Lecturer { LecturerCode = Unique("GV"), FullName = "Locked Lecturer", Email = lecturerUser.Email!, UserId = lecturerUser.Id };
        var student = new Student { StudentCode = Unique("SV"), FullName = "Locked Student", Email = Unique("locked-student") + "@student.edu.vn" };
        await _factory.SeedAsync(lecturer, student);
        var course = new Course { CourseCode = Unique("C"), CourseName = "Locked Course", Credits = 3, LecturerId = lecturer.Id };
        var classroom = new Classroom { ClassCode = Unique("CLS") };
        await _factory.SeedAsync(course, classroom);
        var grade = new StudentGrade
        {
            StudentId = student.Id,
            CourseId = course.Id,
            ClassroomId = classroom.Id,
            Result = GradeResult.Pass,
            IsLocked = true
        };
        await _factory.SeedAsync(grade);

        using var lecturerClient = _factory.CreateClientAs("Lecturer", lecturerUser.Id, lecturerUser.Email);
        var lecturerToken = await lecturerClient.GetAntiForgeryTokenAsync("/Grades/Edit?id=" + grade.Id);
        var lecturerResponse = await lecturerClient.PostFormAsync("/Grades/Edit", lecturerToken,
            ("Id", grade.Id.ToString()),
            ("StudentId", student.Id.ToString()),
            ("CourseId", course.Id.ToString()),
            ("ClassroomId", classroom.Id.ToString()),
            ("Result", GradeResult.Fail.ToString()),
            ("Feedback", "Attempted change"));
        Assert.Equal(HttpStatusCode.OK, lecturerResponse.StatusCode);
        Assert.Equal(GradeResult.Pass, (await _factory.FindAsync(db => db.StudentGrades.Where(item => item.Id == grade.Id)))?.Result);

        using var adminClient = _factory.CreateClientAs("Admin", adminUser.Id, adminUser.Email);
        var adminToken = await adminClient.GetAntiForgeryTokenAsync("/Grades/Edit?id=" + grade.Id);
        var adminResponse = await adminClient.PostFormAsync("/Grades/Edit", adminToken,
            ("Id", grade.Id.ToString()),
            ("StudentId", student.Id.ToString()),
            ("CourseId", course.Id.ToString()),
            ("ClassroomId", classroom.Id.ToString()),
            ("Result", GradeResult.Merit.ToString()),
            ("Feedback", "Reviewed by Admin"));
        Assert.Equal(HttpStatusCode.Redirect, adminResponse.StatusCode);
        var updated = await _factory.FindAsync(db => db.StudentGrades.Where(item => item.Id == grade.Id));
        Assert.Equal(GradeResult.Merit, updated?.Result);
        Assert.Equal(adminUser.Id, updated?.UpdatedByUserId);
    }

    [Theory]
    [InlineData("Student")]
    [InlineData("Lecturer")]
    public async Task Only_admin_can_lock_or_unlock_grades(string role)
    {
        var user = await _factory.EnsureUserAsync(Unique("lock-role"), Unique("lock-role") + "@student.edu.vn");
        var student = new Student { StudentCode = Unique("SV"), FullName = "Lock Student", Email = Unique("lock-student") + "@student.edu.vn", UserId = role == "Student" ? user.Id : null };
        var lecturer = new Lecturer { LecturerCode = Unique("GV"), FullName = "Lock Lecturer", Email = role == "Lecturer" ? user.Email! : Unique("lock-lecturer") + "@student.edu.vn", UserId = role == "Lecturer" ? user.Id : null };
        await _factory.SeedAsync(student, lecturer);
        var course = new Course { CourseCode = Unique("C"), CourseName = "Lock Course", Credits = 2, LecturerId = lecturer.Id };
        var classroom = new Classroom { ClassCode = Unique("CLS") };
        await _factory.SeedAsync(course, classroom);
        var grade = new StudentGrade { StudentId = student.Id, CourseId = course.Id, ClassroomId = classroom.Id };
        await _factory.SeedAsync(grade);

        using var client = _factory.CreateClientAs(role, user.Id, user.Email);
        var response = await client.PostFormAsync("/Grades/SetLock", "not-used-for-forbidden-request",
            ("id", grade.Id.ToString()),
            ("locked", "true"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(40, prefix.Length + 13)];
}
