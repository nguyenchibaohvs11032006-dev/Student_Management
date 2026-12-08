using Student_Management.Models;
using Student_Management.Services.Payments;
using Student_Management.ViewModels;

namespace Student_Management.Services;

public interface IGradeService
{
    Task<StudentGradeIndexViewModel> GetIndexAsync(
        string? search,
        GradeResult? result,
        int? courseId,
        int? classroomId,
        int? studentId,
        int? currentStudentId,
        int? currentLecturerId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<StudentGrade?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Student?> GetCurrentStudentAsync(string? userId, string? email, CancellationToken cancellationToken = default);
    Task<Lecturer?> GetCurrentLecturerAsync(string? userId, string? email, CancellationToken cancellationToken = default);
    Task<StudentGradeEditViewModel?> BuildEditModelAsync(StudentGradeEditViewModel model, CancellationToken cancellationToken = default);
    Task<bool> IsEnrolledAsync(int studentId, int classroomId, CancellationToken cancellationToken = default);
    Task<bool> CanManageCourseAsync(int courseId, int? lecturerId, bool isAdmin, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(int studentId, int courseId, int classroomId, CancellationToken cancellationToken = default);
    Task<StudentGrade> CreateAsync(StudentGradeEditViewModel model, string? updatedByUserId, CancellationToken cancellationToken = default);
    Task<bool> UpdateAsync(int id, StudentGradeEditViewModel model, string? updatedByUserId, bool isAdmin, CancellationToken cancellationToken = default);
    Task<bool> SetLockAsync(int id, bool locked, string? updatedByUserId, CancellationToken cancellationToken = default);
}

public interface IAttendanceService
{
    Task<IReadOnlyList<AttendanceRecord>> GetClassDayAsync(int classroomId, int? classScheduleId, DateTime attendanceDate, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceRecord>> GetStudentHistoryAsync(int studentId, int? classroomId = null, int? classScheduleId = null, CancellationToken cancellationToken = default);
    Task<AttendanceRecord?> GetRecordAsync(int classroomId, int? classScheduleId, int studentId, DateTime attendanceDate, CancellationToken cancellationToken = default);
    Task SaveAsync(int classroomId, int classScheduleId, DateTime attendanceDate, IEnumerable<AttendanceRecord> records, CancellationToken cancellationToken = default);
}

public interface IStudentService
{
    Task<IReadOnlyList<Student>> GetAllAsync(string? search = null, CancellationToken cancellationToken = default);
    Task<Student?> GetByIdAsync(int id, bool includeUser = false, CancellationToken cancellationToken = default);
    Task<Student> CreateAsync(Student student, CancellationToken cancellationToken = default);
    Task<bool> UpdateAsync(Student student, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
}

public interface ILecturerService
{
    Task<IReadOnlyList<Lecturer>> GetAllAsync(string? search = null, CancellationToken cancellationToken = default);
    Task<Lecturer?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Lecturer> CreateAsync(Lecturer lecturer, IEnumerable<int>? courseIds = null, CancellationToken cancellationToken = default);
    Task<bool> UpdateAsync(Lecturer lecturer, IEnumerable<int>? courseIds = null, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
}

public interface ICourseService
{
    Task<IReadOnlyList<Course>> GetAllAsync(string? search = null, CancellationToken cancellationToken = default);
    Task<Course?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Course> CreateAsync(Course course, CancellationToken cancellationToken = default);
    Task<bool> UpdateAsync(Course course, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
}

public interface IClassroomService
{
    Task<IReadOnlyList<Classroom>> GetAllAsync(string? search = null, CancellationToken cancellationToken = default);
    Task<Classroom?> GetByIdAsync(int id, bool includeDetails = false, CancellationToken cancellationToken = default);
    Task<Classroom> CreateAsync(Classroom classroom, CancellationToken cancellationToken = default);
    Task<bool> UpdateAsync(Classroom classroom, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> HasCapacityAsync(int classroomId, CancellationToken cancellationToken = default);
}

public interface IScheduleService
{
    Task<IReadOnlyList<ClassSchedule>> GetSchedulesAsync(int? classroomId = null, int? lecturerId = null, string? status = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ScheduleChangeRequest>> GetChangeRequestsAsync(int? lecturerId = null, string? status = null, CancellationToken cancellationToken = default);
    Task<ScheduleChangeRequest> CreateChangeRequestAsync(ScheduleChangeRequest request, CancellationToken cancellationToken = default);
    Task<bool> ApproveChangeRequestAsync(int requestId, CancellationToken cancellationToken = default);
    Task<bool> CancelChangeRequestAsync(int requestId, CancellationToken cancellationToken = default);
    Task<ScheduleRegistrationRequest?> GetRegistrationRequestAsync(int id, CancellationToken cancellationToken = default);
    Task<ScheduleRegistrationRequest> CreateRegistrationRequestAsync(int studentId, int classroomId, CancellationToken cancellationToken = default);
    Task<bool> ApproveRegistrationAsync(int requestId, string? reviewedByUserId, CancellationToken cancellationToken = default);
    Task<bool> CancelRegistrationAsync(int requestId, CancellationToken cancellationToken = default);
}

public interface ITuitionService
{
    Task<IReadOnlyList<TuitionInvoice>> GetInvoicesAsync(int? studentId = null, string? search = null, string? termName = null, string? status = null, CancellationToken cancellationToken = default);
    Task<TuitionInvoice?> GetInvoiceAsync(int id, bool includePayments = false, CancellationToken cancellationToken = default);
    Task<TuitionInvoice> CreateInvoiceAsync(TuitionInvoice invoice, CancellationToken cancellationToken = default);
    Task<bool> DeleteInvoiceAsync(int id, CancellationToken cancellationToken = default);
    Task<PaymentProcessingResult> AddPaymentAsync(int invoiceId, decimal amount, string paymentMethod, string? note = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TuitionPayment>> GetPaymentsAsync(int invoiceId, CancellationToken cancellationToken = default);
}

