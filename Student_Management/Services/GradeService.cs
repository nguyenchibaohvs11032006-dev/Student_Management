using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;
using Student_Management.ViewModels;

namespace Student_Management.Services;

public sealed class GradeService : IGradeService
{
    private readonly ApplicationDbContext _context;

    public GradeService(ApplicationDbContext context) => _context = context;

    public async Task<StudentGradeIndexViewModel> GetIndexAsync(string? search, GradeResult? result, int? courseId, int? classroomId, int? studentId, int? currentStudentId, int? currentLecturerId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        var query = _context.StudentGrades
            .Include(grade => grade.Student)
            .Include(grade => grade.Course)
            .Include(grade => grade.Classroom)
            .Include(grade => grade.UpdatedByUser)
            .AsNoTracking();

        if (currentStudentId.HasValue) query = query.Where(grade => grade.StudentId == currentStudentId.Value);
        else if (!isAdmin && currentLecturerId.HasValue)
            query = query.Where(grade => grade.Course!.LecturerId == currentLecturerId.Value || grade.Course.LecturerCourses.Any(item => item.LecturerId == currentLecturerId.Value));
        else if (studentId.HasValue) query = query.Where(grade => grade.StudentId == studentId.Value);

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(grade => grade.Student!.StudentCode.Contains(search) || grade.Student.FullName.Contains(search) || grade.Course!.CourseCode.Contains(search) || grade.Course.CourseName.Contains(search));
        if (result.HasValue) query = query.Where(grade => grade.Result == result.Value);
        if (courseId.HasValue) query = query.Where(grade => grade.CourseId == courseId.Value);
        if (classroomId.HasValue) query = query.Where(grade => grade.ClassroomId == classroomId.Value);

        var grades = await query.OrderBy(grade => grade.Student!.FullName).ThenBy(grade => grade.Course!.CourseCode)
            .Select(grade => new StudentGradeListItemViewModel
            {
                Id = grade.Id, StudentId = grade.StudentId, StudentCode = grade.Student!.StudentCode, StudentName = grade.Student.FullName,
                CourseId = grade.CourseId, CourseCode = grade.Course!.CourseCode, CourseName = grade.Course.CourseName,
                ClassroomId = grade.ClassroomId, ClassCode = grade.Classroom!.ClassCode, Result = grade.Result,
                Feedback = grade.Feedback, IsLocked = grade.IsLocked, UpdatedAt = grade.UpdatedAt,
                UpdatedByName = grade.UpdatedByUser!.UserName
            }).ToListAsync(cancellationToken);

        var targets = currentStudentId.HasValue ? new List<StudentGradeEntryTargetViewModel>() : await GetEntryTargetsAsync(currentLecturerId, isAdmin, cancellationToken);
        return new StudentGradeIndexViewModel { Search = search, Result = result, Grades = grades, EntryTargets = targets };
    }

    public Task<StudentGrade?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        _context.StudentGrades.Include(item => item.Student).Include(item => item.Course).Include(item => item.Classroom).FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public Task<Student?> GetCurrentStudentAsync(string? userId, string? email, CancellationToken cancellationToken = default) =>
        _context.Students.FirstOrDefaultAsync(student =>
            (userId != null && student.UserId == userId) ||
            (student.UserId == null && email != null && student.Email == email), cancellationToken);

    public Task<Lecturer?> GetCurrentLecturerAsync(string? userId, string? email, CancellationToken cancellationToken = default) =>
        _context.Lecturers.FirstOrDefaultAsync(lecturer =>
            (userId != null && lecturer.UserId == userId) ||
            (lecturer.UserId == null && email != null && lecturer.Email == email), cancellationToken);

    public async Task<StudentGradeEditViewModel?> BuildEditModelAsync(StudentGradeEditViewModel model, CancellationToken cancellationToken = default)
    {
        var student = await _context.Students.FindAsync(new object[] { model.StudentId }, cancellationToken);
        var course = await _context.Courses.FindAsync(new object[] { model.CourseId }, cancellationToken);
        var classroom = await _context.Classrooms.FindAsync(new object[] { model.ClassroomId }, cancellationToken);
        if (student == null || course == null || classroom == null) return null;
        model.StudentName = student.FullName; model.StudentCode = student.StudentCode; model.CourseName = course.CourseName; model.ClassCode = classroom.ClassCode;
        return model;
    }

    public Task<bool> IsEnrolledAsync(int studentId, int classroomId, CancellationToken cancellationToken = default) => _context.ClassEnrollments.AnyAsync(item => item.StudentId == studentId && item.ClassroomId == classroomId, cancellationToken);
    public Task<bool> ExistsAsync(int studentId, int courseId, int classroomId, CancellationToken cancellationToken = default) => _context.StudentGrades.AnyAsync(item => item.StudentId == studentId && item.CourseId == courseId && item.ClassroomId == classroomId, cancellationToken);

    public Task<bool> CanManageCourseAsync(int courseId, int? lecturerId, bool isAdmin, CancellationToken cancellationToken = default) =>
        isAdmin ? Task.FromResult(true) : _context.Courses.AnyAsync(course => course.Id == courseId && lecturerId.HasValue && (course.LecturerId == lecturerId.Value || course.LecturerCourses.Any(item => item.LecturerId == lecturerId.Value)), cancellationToken);

    public async Task<StudentGrade> CreateAsync(StudentGradeEditViewModel model, string? updatedByUserId, CancellationToken cancellationToken = default)
    {
        if (!await IsEnrolledAsync(model.StudentId, model.ClassroomId, cancellationToken)) throw new InvalidOperationException("The student is not enrolled in this class.");
        if (await ExistsAsync(model.StudentId, model.CourseId, model.ClassroomId, cancellationToken)) throw new InvalidOperationException("A grade already exists for this student, subject, and class.");
        var grade = new StudentGrade { StudentId = model.StudentId, CourseId = model.CourseId, ClassroomId = model.ClassroomId, Result = model.Result, Feedback = Normalize(model.Feedback), UpdatedAt = DateTime.UtcNow, UpdatedByUserId = updatedByUserId };
        _context.StudentGrades.Add(grade); await _context.SaveChangesAsync(cancellationToken); return grade;
    }

    public async Task<bool> UpdateAsync(int id, StudentGradeEditViewModel model, string? updatedByUserId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        var grade = await _context.StudentGrades.FindAsync(new object[] { id }, cancellationToken);
        if (grade == null) return false;
        if (grade.IsLocked && !isAdmin) throw new InvalidOperationException("This grade is locked and can only be changed by an Admin.");
        grade.Result = model.Result; grade.Feedback = Normalize(model.Feedback); grade.UpdatedAt = DateTime.UtcNow; grade.UpdatedByUserId = updatedByUserId;
        await _context.SaveChangesAsync(cancellationToken); return true;
    }

    public async Task<bool> SetLockAsync(int id, bool locked, string? updatedByUserId, CancellationToken cancellationToken = default)
    {
        var grade = await _context.StudentGrades.FindAsync(new object[] { id }, cancellationToken);
        if (grade == null) return false;
        grade.IsLocked = locked; grade.UpdatedAt = DateTime.UtcNow; grade.UpdatedByUserId = updatedByUserId;
        await _context.SaveChangesAsync(cancellationToken); return true;
    }

    private async Task<IList<StudentGradeEntryTargetViewModel>> GetEntryTargetsAsync(int? lecturerId, bool isAdmin, CancellationToken cancellationToken)
    {
        var existing = await _context.StudentGrades.Select(item => new { item.StudentId, item.CourseId, item.ClassroomId }).ToListAsync(cancellationToken);
        var keys = existing.Select(item => $"{item.StudentId}:{item.CourseId}:{item.ClassroomId}").ToHashSet();
        var enrollments = await _context.ClassEnrollments.Include(item => item.Student).Include(item => item.Classroom!).ThenInclude(item => item.Schedules).ThenInclude(item => item.Course).AsNoTracking().ToListAsync(cancellationToken);
        return enrollments.SelectMany(enrollment => enrollment.Classroom?.Schedules.Where(schedule => schedule.Course != null && schedule.Status == ClassSchedule.ApprovedStatus && (isAdmin || (lecturerId.HasValue && (schedule.Course!.LecturerId == lecturerId.Value || schedule.Course.LecturerCourses.Any(item => item.LecturerId == lecturerId.Value))))).Select(schedule => new StudentGradeEntryTargetViewModel
        {
            StudentId = enrollment.StudentId, StudentCode = enrollment.Student?.StudentCode ?? string.Empty, StudentName = enrollment.Student?.FullName ?? string.Empty,
            CourseId = schedule.CourseId, CourseCode = schedule.Course!.CourseCode, CourseName = schedule.Course.CourseName,
            ClassroomId = enrollment.ClassroomId, ClassCode = enrollment.Classroom!.ClassCode
        }) ?? Enumerable.Empty<StudentGradeEntryTargetViewModel>()).Where(item => !keys.Contains($"{item.StudentId}:{item.CourseId}:{item.ClassroomId}")).GroupBy(item => new { item.StudentId, item.CourseId, item.ClassroomId }).Select(group => group.First()).OrderBy(item => item.StudentName).ThenBy(item => item.CourseCode).ToList();
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
