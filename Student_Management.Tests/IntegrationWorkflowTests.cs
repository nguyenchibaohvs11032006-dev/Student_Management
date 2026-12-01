using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Student_Management.Data;
using Student_Management.Models;

namespace Student_Management.Tests;

public sealed class IntegrationWorkflowTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public IntegrationWorkflowTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Student_registration_page_rejects_anonymous_and_allows_student()
    {
        using var anonymous = _factory.CreateClient();
        var anonymousResponse = await anonymous.GetAsync("/Schedule/Register");

        await _factory.EnsureUserAsync("student-auth", "student-auth@student.edu.vn");
        using var student = _factory.CreateClientAs("Student", "student-auth", "student-auth@student.edu.vn");
        var studentResponse = await student.GetAsync("/Schedule/Register");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, studentResponse.StatusCode);
    }

    [Fact]
    public async Task Admin_approving_pending_registration_creates_class_enrollment()
    {
        var studentUser = await _factory.EnsureUserAsync("approval-student", "approval-student@student.edu.vn");
        var lecturerUser = await _factory.EnsureUserAsync("approval-lecturer", "approval-lecturer@student.edu.vn");
        var student = new Student { StudentCode = Unique("SV"), FullName = "Approval Student", Email = studentUser.Email!, UserId = studentUser.Id };
        var lecturer = new Lecturer { LecturerCode = Unique("GV"), FullName = "Approval Lecturer", Email = lecturerUser.Email!, UserId = lecturerUser.Id };
        var course = new Course { CourseCode = Unique("C"), CourseName = "Integration Course", Credits = 3, LecturerId = 0 };
        await _factory.SeedAsync(student, lecturer);
        course.LecturerId = lecturer.Id;
        await _factory.SeedAsync(course);
        var classroom = new Classroom { ClassCode = Unique("CLS"), MaxStudents = 2 };
        await _factory.SeedAsync(classroom);
        var schedule = new ClassSchedule
        {
            ClassroomId = classroom.Id,
            CourseId = course.Id,
            LecturerId = lecturer.Id,
            DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(10, 0, 0),
            Room = "A101",
            Status = ClassSchedule.ApprovedStatus
        };
        var request = new ScheduleRegistrationRequest { StudentId = student.Id, ClassroomId = classroom.Id };
        await _factory.SeedAsync(schedule, request);

        using var client = _factory.CreateClientAs("Admin", "admin-test", "admin-test@student.edu.vn");
        var token = await client.GetAntiForgeryTokenAsync("/Schedule/RegistrationRequests");
        var response = await client.PostFormAsync("/Schedule/ApproveRegistration", token, ("id", request.Id.ToString()));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var enrollment = await _factory.FindAsync(db => db.ClassEnrollments.Where(item => item.StudentId == student.Id && item.ClassroomId == classroom.Id));
        var savedRequest = await _factory.FindAsync(db => db.ScheduleRegistrationRequests.Where(item => item.Id == request.Id));
        Assert.NotNull(enrollment);
        Assert.Equal(ScheduleRegistrationRequest.ApprovedStatus, savedRequest?.Status);
    }

    [Fact]
    public async Task Admin_approval_respects_class_capacity()
    {
        var studentUser = await _factory.EnsureUserAsync("capacity-student", "capacity-student@student.edu.vn");
        var student = new Student { StudentCode = Unique("SV"), FullName = "Capacity Student", Email = studentUser.Email!, UserId = studentUser.Id };
        var lecturer = new Lecturer { LecturerCode = Unique("GV"), FullName = "Capacity Lecturer", Email = Unique("lecturer") + "@student.edu.vn" };
        await _factory.SeedAsync(student, lecturer);
        var course = new Course { CourseCode = Unique("C"), CourseName = "Capacity Course", Credits = 2, LecturerId = lecturer.Id };
        var classroom = new Classroom { ClassCode = Unique("CLS"), MaxStudents = 1 };
        await _factory.SeedAsync(course, classroom);
        var enrolledStudent = new Student { StudentCode = Unique("SV"), FullName = "Existing Student", Email = Unique("existing") + "@student.edu.vn" };
        await _factory.SeedAsync(enrolledStudent, new ClassEnrollment { StudentId = enrolledStudent.Id, ClassroomId = classroom.Id });
        var schedule = new ClassSchedule { ClassroomId = classroom.Id, CourseId = course.Id, LecturerId = lecturer.Id, DayOfWeek = DayOfWeek.Tuesday, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(9, 0, 0), Room = "B101", Status = ClassSchedule.ApprovedStatus };
        var request = new ScheduleRegistrationRequest { StudentId = student.Id, ClassroomId = classroom.Id };
        await _factory.SeedAsync(schedule, request);

        using var client = _factory.CreateClientAs("Admin", "admin-capacity", "admin-capacity@student.edu.vn");
        var token = await client.GetAntiForgeryTokenAsync("/Schedule/RegistrationRequests");
        var response = await client.PostFormAsync("/Schedule/ApproveRegistration", token, ("id", request.Id.ToString()));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Null(await _factory.FindAsync(db => db.ClassEnrollments.Where(item => item.StudentId == student.Id && item.ClassroomId == classroom.Id)));
        var savedRequest = await _factory.FindAsync(db => db.ScheduleRegistrationRequests.Where(item => item.Id == request.Id));
        Assert.Equal(ScheduleRegistrationRequest.PendingStatus, savedRequest?.Status);
    }

    [Fact]
    public async Task Lecturer_can_review_owned_class_but_not_other_lecturers_class()
    {
        var lecturerUser = await _factory.EnsureUserAsync("review-lecturer", "review-lecturer@student.edu.vn");
        var otherLecturer = new Lecturer { LecturerCode = Unique("GV"), FullName = "Other Lecturer", Email = Unique("other") + "@student.edu.vn" };
        var lecturer = new Lecturer { LecturerCode = Unique("GV"), FullName = "Review Lecturer", Email = lecturerUser.Email!, UserId = lecturerUser.Id };
        var student = new Student { StudentCode = Unique("SV"), FullName = "Review Student", Email = Unique("reviewstudent") + "@student.edu.vn" };
        await _factory.SeedAsync(lecturer, otherLecturer, student);
        var course = new Course { CourseCode = Unique("C"), CourseName = "Review Course", Credits = 2, LecturerId = otherLecturer.Id };
        var classroom = new Classroom { ClassCode = Unique("CLS"), MaxStudents = 10 };
        await _factory.SeedAsync(course, classroom);
        var schedule = new ClassSchedule { ClassroomId = classroom.Id, CourseId = course.Id, LecturerId = otherLecturer.Id, DayOfWeek = DayOfWeek.Wednesday, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(9, 0, 0), Room = "C101", Status = ClassSchedule.ApprovedStatus };
        var request = new ScheduleRegistrationRequest { StudentId = student.Id, ClassroomId = classroom.Id };
        await _factory.SeedAsync(schedule, request);

        using var client = _factory.CreateClientAs("Lecturer", lecturerUser.Id, lecturerUser.Email);
        var response = await client.GetAsync("/Schedule/RegistrationRequests");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(classroom.ClassCode, html);
    }

    [Fact]
    public async Task Lecturer_attendance_post_saves_absent_record_for_enrolled_student()
    {
        var lecturerUser = await _factory.EnsureUserAsync("attendance-lecturer", "attendance-lecturer@student.edu.vn");
        var lecturer = new Lecturer { LecturerCode = Unique("GV"), FullName = "Attendance Lecturer", Email = lecturerUser.Email!, UserId = lecturerUser.Id };
        var student = new Student { StudentCode = Unique("SV"), FullName = "Attendance Student", Email = Unique("attstudent") + "@student.edu.vn" };
        await _factory.SeedAsync(lecturer, student);
        var course = new Course { CourseCode = Unique("C"), CourseName = "Attendance Course", Credits = 2, LecturerId = lecturer.Id };
        var classroom = new Classroom { ClassCode = Unique("CLS"), MaxStudents = 10 };
        await _factory.SeedAsync(course, classroom);
        var schedule = new ClassSchedule { ClassroomId = classroom.Id, CourseId = course.Id, LecturerId = lecturer.Id, DayOfWeek = DayOfWeek.Thursday, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(9, 0, 0), Room = "D101", Status = ClassSchedule.ApprovedStatus };
        await _factory.SeedAsync(schedule, new ClassEnrollment { StudentId = student.Id, ClassroomId = classroom.Id });

        using var client = _factory.CreateClientAs("Lecturer", lecturerUser.Id, lecturerUser.Email);
        var token = await client.GetAntiForgeryTokenAsync($"/Attendance/Session?classroomId={classroom.Id}&classScheduleId={schedule.Id}");
        var response = await client.PostFormAsync("/Attendance/Session", token,
            ("ClassroomId", classroom.Id.ToString()),
            ("ClassScheduleId", schedule.Id.ToString()),
            ("AttendanceDate", DateTime.Today.ToString("yyyy-MM-dd")),
            ("Rows[0].StudentId", student.Id.ToString()),
            ("Rows[0].Status", "Absent"),
            ("Rows[0].Periods", "2"),
            ("Rows[0].Note", "Integration test"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var record = await _factory.FindAsync(db => db.AttendanceRecords.Where(item => item.StudentId == student.Id && item.ClassScheduleId == schedule.Id));
        Assert.NotNull(record);
        Assert.Equal("Absent", record?.Status);
        Assert.Equal(2, record?.Periods);
    }

    [Fact]
    public async Task Admin_can_create_tuition_invoice_and_persists_it()
    {
        var student = new Student { StudentCode = Unique("SV"), FullName = "Tuition Student", Email = Unique("tuition") + "@student.edu.vn" };
        await _factory.SeedAsync(student);
        using var client = _factory.CreateClientAs("Admin", "tuition-admin", "tuition-admin@student.edu.vn");
        var token = await client.GetAntiForgeryTokenAsync("/Tuition/Create");
        var response = await client.PostFormAsync("/Tuition/Create", token,
            ("StudentId", student.Id.ToString()),
            ("TermName", "2026-S1"),
            ("TotalAmount", "300000"),
            ("DueDate", DateTime.Today.AddDays(30).ToString("yyyy-MM-dd")),
            ("Note", "Integration invoice"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var invoice = await _factory.FindAsync(db => db.TuitionInvoices.Where(item => item.StudentId == student.Id && item.TermName == "2026-S1"));
        Assert.NotNull(invoice);
        Assert.Equal(300000m, invoice?.TotalAmount);
    }

    private static string Unique(string prefix) => $"{prefix}{Guid.NewGuid():N}"[..Math.Min(18, prefix.Length + 12)];
}

internal static class HttpClientTestExtensions
{
    private static readonly Regex AntiForgeryRegex = new(
        "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static async Task<string> GetAntiForgeryTokenAsync(this HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        var match = AntiForgeryRegex.Match(html);
        Assert.True(match.Success, $"No antiforgery token found in {path}.");
        return match.Groups[1].Value;
    }

    public static async Task<HttpResponseMessage> PostFormAsync(this HttpClient client, string path, string token, params (string Key, string Value)[] values)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new FormUrlEncodedContent(values
                .Append(("__RequestVerificationToken", token))
                .Select(value => new KeyValuePair<string, string>(value.Item1, value.Item2)))
        };
        return await client.SendAsync(request);
    }
}
