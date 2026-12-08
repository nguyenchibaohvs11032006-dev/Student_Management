using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;

namespace Student_Management.Services;

public sealed class AttendanceService : IAttendanceService
{
    private readonly ApplicationDbContext _context;
    public AttendanceService(ApplicationDbContext context) => _context = context;

    public Task<IReadOnlyList<AttendanceRecord>> GetClassDayAsync(int classroomId, int? classScheduleId, DateTime attendanceDate, CancellationToken cancellationToken = default) =>
        _context.AttendanceRecords.Where(item => item.ClassroomId == classroomId && (!classScheduleId.HasValue || item.ClassScheduleId == classScheduleId) && item.AttendanceDate == attendanceDate.Date).Include(item => item.Student).AsNoTracking().ToListAsync(cancellationToken).ContinueWith(task => (IReadOnlyList<AttendanceRecord>)task.Result, cancellationToken);

    public Task<IReadOnlyList<AttendanceRecord>> GetStudentHistoryAsync(int studentId, int? classroomId = null, int? classScheduleId = null, CancellationToken cancellationToken = default) =>
        _context.AttendanceRecords.Where(item => item.StudentId == studentId && (!classroomId.HasValue || item.ClassroomId == classroomId) && (!classScheduleId.HasValue || item.ClassScheduleId == classScheduleId)).OrderByDescending(item => item.AttendanceDate).AsNoTracking().ToListAsync(cancellationToken).ContinueWith(task => (IReadOnlyList<AttendanceRecord>)task.Result, cancellationToken);

    public Task<AttendanceRecord?> GetRecordAsync(int classroomId, int? classScheduleId, int studentId, DateTime attendanceDate, CancellationToken cancellationToken = default) => _context.AttendanceRecords.FirstOrDefaultAsync(item => item.ClassroomId == classroomId && item.ClassScheduleId == classScheduleId && item.StudentId == studentId && item.AttendanceDate == attendanceDate.Date, cancellationToken);

    public async Task SaveAsync(int classroomId, int classScheduleId, DateTime attendanceDate, IEnumerable<AttendanceRecord> records, CancellationToken cancellationToken = default)
    {
        foreach (var item in records)
        {
            if (!await _context.ClassEnrollments.AnyAsync(enrollment => enrollment.ClassroomId == classroomId && enrollment.StudentId == item.StudentId, cancellationToken)) continue;
            var record = await GetRecordAsync(classroomId, classScheduleId, item.StudentId, attendanceDate, cancellationToken) ?? new AttendanceRecord { ClassroomId = classroomId, ClassScheduleId = classScheduleId, StudentId = item.StudentId, AttendanceDate = attendanceDate.Date };
            record.Status = item.Status == "Absent" ? "Absent" : "Present";
            record.Periods = record.Status == "Absent" ? Math.Max(1, item.Periods) : 0;
            record.Note = item.Note;
            if (record.Id == 0) _context.AttendanceRecords.Add(record);
        }
        await _context.SaveChangesAsync(cancellationToken);
    }
}

public sealed class StudentService : IStudentService
{
    private readonly ApplicationDbContext _context;
    public StudentService(ApplicationDbContext context) => _context = context;
    public async Task<IReadOnlyList<Student>> GetAllAsync(string? search = null, CancellationToken cancellationToken = default) { var query = _context.Students.AsNoTracking(); if (!string.IsNullOrWhiteSpace(search)) query = query.Where(item => item.StudentCode.Contains(search) || item.FullName.Contains(search) || item.Email.Contains(search)); return await query.OrderBy(item => item.FullName).ToListAsync(cancellationToken); }
    public Task<Student?> GetByIdAsync(int id, bool includeUser = false, CancellationToken cancellationToken = default)
    {
        IQueryable<Student> query = _context.Students;
        if (includeUser) query = query.Include(item => item.User);
        return query.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
    }
    public async Task<Student> CreateAsync(Student student, CancellationToken cancellationToken = default) { _context.Students.Add(student); await _context.SaveChangesAsync(cancellationToken); return student; }
    public async Task<bool> UpdateAsync(Student student, CancellationToken cancellationToken = default) { if (!await _context.Students.AnyAsync(item => item.Id == student.Id, cancellationToken)) return false; _context.Students.Update(student); await _context.SaveChangesAsync(cancellationToken); return true; }
    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default) { var item = await _context.Students.FindAsync(new object[] { id }, cancellationToken); if (item == null) return false; _context.Students.Remove(item); await _context.SaveChangesAsync(cancellationToken); return true; }
}

public sealed class LecturerService : ILecturerService
{
    private readonly ApplicationDbContext _context;
    public LecturerService(ApplicationDbContext context) => _context = context;
    public async Task<IReadOnlyList<Lecturer>> GetAllAsync(string? search = null, CancellationToken cancellationToken = default) { var query = _context.Lecturers.Include(item => item.DepartmentReference).Include(item => item.LecturerCourses).ThenInclude(item => item.Course).AsNoTracking(); if (!string.IsNullOrWhiteSpace(search)) query = query.Where(item => item.LecturerCode.Contains(search) || item.FullName.Contains(search) || item.Email.Contains(search) || (item.Department != null && item.Department.Contains(search)) || (item.DepartmentReference != null && item.DepartmentReference.Name.Contains(search))); return await query.OrderBy(item => item.FullName).ToListAsync(cancellationToken); }
    public Task<Lecturer?> GetByIdAsync(int id, CancellationToken cancellationToken = default) => _context.Lecturers.Include(item => item.DepartmentReference).Include(item => item.Courses).Include(item => item.LecturerCourses).ThenInclude(item => item.Course).AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
    public async Task<Lecturer> CreateAsync(Lecturer lecturer, IEnumerable<int>? courseIds = null, CancellationToken cancellationToken = default) { _context.Lecturers.Add(lecturer); await _context.SaveChangesAsync(cancellationToken); await SaveAssignmentsAsync(lecturer.Id, courseIds, cancellationToken); return lecturer; }
    public async Task<bool> UpdateAsync(Lecturer lecturer, IEnumerable<int>? courseIds = null, CancellationToken cancellationToken = default) { var item = await _context.Lecturers.FindAsync(new object[] { lecturer.Id }, cancellationToken); if (item == null) return false; item.LecturerCode = lecturer.LecturerCode; item.FullName = lecturer.FullName; item.Email = lecturer.Email; item.Department = lecturer.Department; item.DepartmentId = lecturer.DepartmentId; item.PhoneNumber = lecturer.PhoneNumber; await SaveAssignmentsAsync(item.Id, courseIds, cancellationToken); await _context.SaveChangesAsync(cancellationToken); return true; }
    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default) { var item = await _context.Lecturers.FindAsync(new object[] { id }, cancellationToken); if (item == null) return false; _context.Lecturers.Remove(item); await _context.SaveChangesAsync(cancellationToken); return true; }
    private async Task SaveAssignmentsAsync(int lecturerId, IEnumerable<int>? courseIds, CancellationToken cancellationToken) { var old = await _context.LecturerCourses.Where(item => item.LecturerId == lecturerId).ToListAsync(cancellationToken); _context.LecturerCourses.RemoveRange(old); foreach (var courseId in (courseIds ?? Enumerable.Empty<int>()).Distinct()) if (await _context.Courses.AnyAsync(item => item.Id == courseId, cancellationToken)) _context.LecturerCourses.Add(new LecturerCourse { LecturerId = lecturerId, CourseId = courseId }); await _context.SaveChangesAsync(cancellationToken); }
}

public sealed class CourseService : ICourseService
{
    private readonly ApplicationDbContext _context;
    public CourseService(ApplicationDbContext context) => _context = context;
    public async Task<IReadOnlyList<Course>> GetAllAsync(string? search = null, CancellationToken cancellationToken = default) { var query = _context.Courses.Include(item => item.Lecturer).Include(item => item.LecturerCourses).ThenInclude(item => item.Lecturer).AsNoTracking(); if (!string.IsNullOrWhiteSpace(search)) query = query.Where(item => item.CourseCode.Contains(search) || item.CourseName.Contains(search)); return await query.OrderBy(item => item.CourseCode).ToListAsync(cancellationToken); }
    public Task<Course?> GetByIdAsync(int id, CancellationToken cancellationToken = default) => _context.Courses.Include(item => item.Lecturer).Include(item => item.LecturerCourses).ThenInclude(item => item.Lecturer).AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
    public async Task<Course> CreateAsync(Course course, CancellationToken cancellationToken = default) { _context.Courses.Add(course); await _context.SaveChangesAsync(cancellationToken); return course; }
    public async Task<bool> UpdateAsync(Course course, CancellationToken cancellationToken = default) { if (!await _context.Courses.AnyAsync(item => item.Id == course.Id, cancellationToken)) return false; _context.Courses.Update(course); await _context.SaveChangesAsync(cancellationToken); return true; }
    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default) { var item = await _context.Courses.FindAsync(new object[] { id }, cancellationToken); if (item == null) return false; _context.Courses.Remove(item); await _context.SaveChangesAsync(cancellationToken); return true; }
}

public sealed class ClassroomService : IClassroomService
{
    private readonly ApplicationDbContext _context;
    public ClassroomService(ApplicationDbContext context) => _context = context;
    public async Task<IReadOnlyList<Classroom>> GetAllAsync(string? search = null, CancellationToken cancellationToken = default) { var query = _context.Classrooms.Include(item => item.Enrollments).Include(item => item.Schedules).ThenInclude(item => item.Course).AsNoTracking(); if (!string.IsNullOrWhiteSpace(search)) query = query.Where(item => item.ClassCode.Contains(search) || item.Schedules.Any(schedule => schedule.Course != null && schedule.Course.CourseName.Contains(search))); return await query.OrderBy(item => item.ClassCode).ToListAsync(cancellationToken); }
    public Task<Classroom?> GetByIdAsync(int id, bool includeDetails = false, CancellationToken cancellationToken = default) { IQueryable<Classroom> query = _context.Classrooms; if (includeDetails) query = query.Include(item => item.Enrollments).ThenInclude(item => item.Student).Include(item => item.Schedules).ThenInclude(item => item.Course).Include(item => item.Schedules).ThenInclude(item => item.Lecturer); return query.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken); }
    public async Task<Classroom> CreateAsync(Classroom classroom, CancellationToken cancellationToken = default) { _context.Classrooms.Add(classroom); await _context.SaveChangesAsync(cancellationToken); return classroom; }
    public async Task<bool> UpdateAsync(Classroom classroom, CancellationToken cancellationToken = default) { var item = await _context.Classrooms.FindAsync(new object[] { classroom.Id }, cancellationToken); if (item == null) return false; item.ClassCode = classroom.ClassCode; item.MaxStudents = classroom.MaxStudents; await _context.SaveChangesAsync(cancellationToken); return true; }
    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default) { var item = await _context.Classrooms.FindAsync(new object[] { id }, cancellationToken); if (item == null) return false; _context.Classrooms.Remove(item); await _context.SaveChangesAsync(cancellationToken); return true; }
    public async Task<bool> HasCapacityAsync(int classroomId, CancellationToken cancellationToken = default) { var classroom = await _context.Classrooms.Include(item => item.Enrollments).FirstOrDefaultAsync(item => item.Id == classroomId, cancellationToken); return classroom != null && classroom.Enrollments.Count < classroom.MaxStudents; }
}
