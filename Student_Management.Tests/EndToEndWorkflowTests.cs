using System.Net;
using Microsoft.EntityFrameworkCore;
using Student_Management.Models;

namespace Student_Management.Tests;

public sealed class EndToEndWorkflowTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public EndToEndWorkflowTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Lecturer_submits_schedule_request_and_admin_approval_persists_approved_schedule()
    {
        var lecturerUser = await _factory.EnsureUserAsync(
            Unique("schedule-lecturer"),
            Unique("schedule-lecturer") + "@student.edu.vn");
        var lecturer = new Lecturer
        {
            LecturerCode = Unique("GV"),
            FullName = "E2E Lecturer",
            Email = lecturerUser.Email!,
            UserId = lecturerUser.Id
        };
        var classroom = new Classroom { ClassCode = Unique("CLS"), MaxStudents = 20 };
        await _factory.SeedAsync(lecturer, classroom);
        var course = new Course
        {
            CourseCode = Unique("C"),
            CourseName = "E2E Schedule Course",
            Credits = 3,
            LecturerId = lecturer.Id
        };
        await _factory.SeedAsync(course);

        using var lecturerClient = _factory.CreateClientAs("Lecturer", lecturerUser.Id, lecturerUser.Email);
        var lecturerToken = await lecturerClient.GetAntiForgeryTokenAsync("/LecturerSchedules/Create");
        var createResponse = await lecturerClient.PostFormAsync("/LecturerSchedules/Create", lecturerToken,
            ("ClassroomId", classroom.Id.ToString()),
            ("CourseId", course.Id.ToString()),
            ("DayOfWeek", DayOfWeek.Monday.ToString()),
            ("StartTime", "08:00"),
            ("EndTime", "10:00"),
            ("Periods", "2"),
            ("Room", "E2E-101"),
            ("Note", "E2E schedule request"));

        Assert.Equal(HttpStatusCode.Redirect, createResponse.StatusCode);
        var pendingRequest = await _factory.FindAsync(db => db.ScheduleChangeRequests
            .Where(item => item.LecturerId == lecturer.Id && item.ClassroomId == classroom.Id));
        Assert.NotNull(pendingRequest);
        Assert.Equal(ClassSchedule.PendingStatus, pendingRequest?.Status);

        using var adminClient = _factory.CreateClientAs("Admin", Unique("schedule-admin"));
        var adminToken = await adminClient.GetAntiForgeryTokenAsync("/AdminScheduleRequests");
        var approveResponse = await adminClient.PostFormAsync("/AdminScheduleRequests/Approve", adminToken,
            ("id", pendingRequest!.Id.ToString()));

        Assert.Equal(HttpStatusCode.Redirect, approveResponse.StatusCode);
        var approvedRequest = await _factory.FindAsync(db => db.ScheduleChangeRequests
            .Where(item => item.Id == pendingRequest.Id));
        var approvedSchedule = await _factory.FindAsync(db => db.ClassSchedules
            .Where(item => item.ClassroomId == classroom.Id && item.CourseId == course.Id));
        Assert.Equal(ClassSchedule.ApprovedStatus, approvedRequest?.Status);
        Assert.NotNull(approvedSchedule);
        Assert.Equal(ClassSchedule.ApprovedStatus, approvedSchedule?.Status);
        Assert.Equal(new TimeSpan(8, 0, 0), approvedSchedule?.StartTime);
        Assert.Equal("E2E-101", approvedSchedule?.Room);
    }

    [Fact]
    public async Task Student_registration_then_admin_approval_creates_enrollment_and_duplicate_is_rejected()
    {
        var studentUser = await _factory.EnsureUserAsync(
            Unique("registration-student"),
            Unique("registration-student") + "@student.edu.vn");
        var student = new Student
        {
            StudentCode = Unique("SV"),
            FullName = "E2E Student",
            Email = studentUser.Email!,
            UserId = studentUser.Id
        };
        var lecturer = new Lecturer
        {
            LecturerCode = Unique("GV"),
            FullName = "E2E Registration Lecturer",
            Email = Unique("registration-lecturer") + "@student.edu.vn"
        };
        var course = new Course
        {
            CourseCode = Unique("C"),
            CourseName = "E2E Registration Course",
            Credits = 2,
            LecturerId = 0
        };
        await _factory.SeedAsync(student, lecturer);
        course.LecturerId = lecturer.Id;
        var classroom = new Classroom { ClassCode = Unique("CLS"), MaxStudents = 1 };
        await _factory.SeedAsync(course, classroom);
        var schedule = new ClassSchedule
        {
            ClassroomId = classroom.Id,
            CourseId = course.Id,
            LecturerId = lecturer.Id,
            DayOfWeek = DayOfWeek.Tuesday,
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(11, 0, 0),
            Room = "E2E-201",
            Status = ClassSchedule.ApprovedStatus
        };
        await _factory.SeedAsync(schedule);

        using var studentClient = _factory.CreateClientAs("Student", studentUser.Id, studentUser.Email);
        var studentToken = await studentClient.GetAntiForgeryTokenAsync("/Schedule/Register");
        var registrationResponse = await studentClient.PostFormAsync("/Schedule/Enroll", studentToken,
            ("classroomId", classroom.Id.ToString()));

        Assert.Equal(HttpStatusCode.Redirect, registrationResponse.StatusCode);
        var pendingRequest = await _factory.FindAsync(db => db.ScheduleRegistrationRequests
            .Where(item => item.StudentId == student.Id && item.ClassroomId == classroom.Id));
        Assert.NotNull(pendingRequest);
        Assert.Equal(ScheduleRegistrationRequest.PendingStatus, pendingRequest?.Status);

        using var adminClient = _factory.CreateClientAs("Admin", Unique("registration-admin"));
        var adminToken = await adminClient.GetAntiForgeryTokenAsync("/Schedule/RegistrationRequests");
        var approvalResponse = await adminClient.PostFormAsync("/Schedule/ApproveRegistration", adminToken,
            ("id", pendingRequest!.Id.ToString()));

        Assert.Equal(HttpStatusCode.Redirect, approvalResponse.StatusCode);
        Assert.NotNull(await _factory.FindAsync(db => db.ClassEnrollments
            .Where(item => item.StudentId == student.Id && item.ClassroomId == classroom.Id)));

        var duplicateToken = await studentClient.GetAntiForgeryTokenAsync("/Schedule/Register");
        var duplicateResponse = await studentClient.PostFormAsync("/Schedule/Enroll", duplicateToken,
            ("classroomId", classroom.Id.ToString()));

        Assert.Equal(HttpStatusCode.Redirect, duplicateResponse.StatusCode);
        Assert.Equal(1, await _factory.GetRequiredAsync(db => db.ClassEnrollments
            .Count(item => item.StudentId == student.Id && item.ClassroomId == classroom.Id)));
    }

    [Fact]
    public async Task Student_registration_is_not_approved_when_class_is_at_capacity()
    {
        var studentUser = await _factory.EnsureUserAsync(
            Unique("capacity-e2e-student"),
            Unique("capacity-e2e-student") + "@student.edu.vn");
        var student = new Student
        {
            StudentCode = Unique("SV"),
            FullName = "E2E Capacity Student",
            Email = studentUser.Email!,
            UserId = studentUser.Id
        };
        var enrolledStudent = new Student
        {
            StudentCode = Unique("SV"),
            FullName = "E2E Existing Student",
            Email = Unique("existing-e2e") + "@student.edu.vn"
        };
        var lecturer = new Lecturer
        {
            LecturerCode = Unique("GV"),
            FullName = "E2E Capacity Lecturer",
            Email = Unique("capacity-e2e-lecturer") + "@student.edu.vn"
        };
        await _factory.SeedAsync(student, enrolledStudent, lecturer);
        var course = new Course
        {
            CourseCode = Unique("C"),
            CourseName = "E2E Capacity Course",
            Credits = 2,
            LecturerId = lecturer.Id
        };
        var classroom = new Classroom { ClassCode = Unique("CLS"), MaxStudents = 1 };
        await _factory.SeedAsync(course, classroom);
        await _factory.SeedAsync(new ClassEnrollment { StudentId = enrolledStudent.Id, ClassroomId = classroom.Id });
        var schedule = new ClassSchedule
        {
            ClassroomId = classroom.Id,
            CourseId = course.Id,
            LecturerId = lecturer.Id,
            DayOfWeek = DayOfWeek.Wednesday,
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(10, 0, 0),
            Room = "E2E-301",
            Status = ClassSchedule.ApprovedStatus
        };
        await _factory.SeedAsync(schedule);

        var request = new ScheduleRegistrationRequest
        {
            StudentId = student.Id,
            ClassroomId = classroom.Id,
            Status = ScheduleRegistrationRequest.PendingStatus
        };
        await _factory.SeedAsync(request);

        using var adminClient = _factory.CreateClientAs("Admin", Unique("capacity-e2e-admin"));
        var adminToken = await adminClient.GetAntiForgeryTokenAsync("/Schedule/RegistrationRequests");
        var response = await adminClient.PostFormAsync("/Schedule/ApproveRegistration", adminToken,
            ("id", request!.Id.ToString()));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Null(await _factory.FindAsync(db => db.ClassEnrollments
            .Where(item => item.StudentId == student.Id && item.ClassroomId == classroom.Id)));
        var savedRequest = await _factory.FindAsync(db => db.ScheduleRegistrationRequests
            .Where(item => item.Id == request.Id));
        Assert.Equal(ScheduleRegistrationRequest.PendingStatus, savedRequest?.Status);
    }

    [Fact]
    public async Task Lecturer_attendance_journey_persists_normalized_absence_and_is_visible_on_reload()
    {
        var lecturerUser = await _factory.EnsureUserAsync(
            Unique("attendance-e2e-lecturer"),
            Unique("attendance-e2e-lecturer") + "@student.edu.vn");
        var lecturer = new Lecturer
        {
            LecturerCode = Unique("GV"),
            FullName = "E2E Attendance Lecturer",
            Email = lecturerUser.Email!,
            UserId = lecturerUser.Id
        };
        var student = new Student
        {
            StudentCode = Unique("SV"),
            FullName = "E2E Attendance Student",
            Email = Unique("attendance-e2e-student") + "@student.edu.vn"
        };
        await _factory.SeedAsync(lecturer, student);
        var course = new Course
        {
            CourseCode = Unique("C"),
            CourseName = "E2E Attendance Course",
            Credits = 2,
            LecturerId = lecturer.Id
        };
        var classroom = new Classroom { ClassCode = Unique("CLS"), MaxStudents = 10 };
        await _factory.SeedAsync(course, classroom);
        await _factory.SeedAsync(new ClassEnrollment { StudentId = student.Id, ClassroomId = classroom.Id });
        var schedule = new ClassSchedule
        {
            ClassroomId = classroom.Id,
            CourseId = course.Id,
            LecturerId = lecturer.Id,
            DayOfWeek = DayOfWeek.Thursday,
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(10, 0, 0),
            Periods = 2,
            Room = "E2E-401",
            Status = ClassSchedule.ApprovedStatus
        };
        await _factory.SeedAsync(schedule);

        using var lecturerClient = _factory.CreateClientAs("Lecturer", lecturerUser.Id, lecturerUser.Email);
        var token = await lecturerClient.GetAntiForgeryTokenAsync(
            $"/Attendance/Session?classroomId={classroom.Id}&classScheduleId={schedule.Id}");
        var saveResponse = await lecturerClient.PostFormAsync("/Attendance/Session", token,
            ("ClassroomId", classroom.Id.ToString()),
            ("ClassScheduleId", schedule.Id.ToString()),
            ("AttendanceDate", DateTime.Today.ToString("yyyy-MM-dd")),
            ("Rows[0].StudentId", student.Id.ToString()),
            ("Rows[0].Status", "Absent"),
            ("Rows[0].Periods", "0"),
            ("Rows[0].Note", "E2E absence"));

        Assert.Equal(HttpStatusCode.Redirect, saveResponse.StatusCode);
        var record = await _factory.FindAsync(db => db.AttendanceRecords
            .Where(item => item.StudentId == student.Id && item.ClassScheduleId == schedule.Id));
        Assert.NotNull(record);
        Assert.Equal("Absent", record?.Status);
        Assert.Equal(1, record?.Periods);

        var reload = await lecturerClient.GetAsync(
            $"/Attendance/Session?classroomId={classroom.Id}&classScheduleId={schedule.Id}");
        Assert.Equal(HttpStatusCode.OK, reload.StatusCode);
        var html = await reload.Content.ReadAsStringAsync();
        Assert.Contains("E2E Attendance Course", html);
        Assert.Contains("E2E absence", html);
    }

    [Fact]
    public async Task Admin_creates_invoice_and_student_payment_completes_tuition_journey()
    {
        var studentUser = await _factory.EnsureUserAsync(
            Unique("tuition-e2e-student"),
            Unique("tuition-e2e-student") + "@student.edu.vn");
        var student = new Student
        {
            StudentCode = Unique("SV"),
            FullName = "E2E Tuition Student",
            Email = studentUser.Email!,
            UserId = studentUser.Id
        };
        await _factory.SeedAsync(student);

        using var adminClient = _factory.CreateClientAs("Admin", Unique("tuition-e2e-admin"));
        var createToken = await adminClient.GetAntiForgeryTokenAsync("/Tuition/Create");
        var createResponse = await adminClient.PostFormAsync("/Tuition/Create", createToken,
            ("StudentId", student.Id.ToString()),
            ("TermName", "E2E-2026-S1"),
            ("TotalAmount", "300000"),
            ("DueDate", DateTime.Today.AddDays(30).ToString("yyyy-MM-dd")),
            ("Note", "E2E tuition invoice"));

        Assert.Equal(HttpStatusCode.Redirect, createResponse.StatusCode);
        var invoice = await _factory.FindAsync(db => db.TuitionInvoices
            .Where(item => item.StudentId == student.Id && item.TermName == "E2E-2026-S1"));
        Assert.NotNull(invoice);
        Assert.Equal("Unpaid", invoice?.Status);
        Assert.Equal(300000m, invoice?.RemainingAmount);

        using var studentClient = _factory.CreateClientAs("Student", studentUser.Id, studentUser.Email);
        var paymentToken = await studentClient.GetAntiForgeryTokenAsync($"/StudentTuition/Payment?id={invoice!.Id}");
        var paymentResponse = await studentClient.PostFormAsync($"/StudentTuition/Payment?id={invoice.Id}", paymentToken,
            ("InvoiceId", invoice.Id.ToString()),
            ("Amount", "300000"),
            ("PaymentMethod", "Bank transfer"),
            ("Note", "E2E payment"));

        Assert.Equal(HttpStatusCode.Redirect, paymentResponse.StatusCode);
        var paidInvoice = await _factory.FindAsync(db => db.TuitionInvoices
            .Where(item => item.Id == invoice.Id));
        var payment = await _factory.FindAsync(db => db.TuitionPayments
            .Where(item => item.InvoiceId == invoice.Id));
        Assert.Equal("Paid", paidInvoice?.Status);
        Assert.Equal(0m, paidInvoice?.RemainingAmount);
        Assert.Equal(300000m, payment?.Amount);

        var studentIndex = await studentClient.GetAsync("/StudentTuition");
        Assert.Equal(HttpStatusCode.OK, studentIndex.StatusCode);
        var html = await studentIndex.Content.ReadAsStringAsync();
        Assert.Contains("E2E-2026-S1", html);
    }

    [Theory]
    [InlineData("Student", "/Tuition/Index", HttpStatusCode.Forbidden)]
    [InlineData("Lecturer", "/Tuition/Index", HttpStatusCode.Forbidden)]
    public async Task Wrong_role_cannot_access_admin_only_tuition_endpoint(string role, string path, HttpStatusCode expectedStatus)
    {
        using var client = _factory.CreateClientAs(role, Unique($"{role.ToLowerInvariant()}-auth"));

        var response = await client.GetAsync(path);

        Assert.Equal(expectedStatus, response.StatusCode);
    }

    [Fact]
    public async Task Anonymous_user_cannot_access_student_registration_endpoint()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/Schedule/Register");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(40, prefix.Length + 13)];
}
