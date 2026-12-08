using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;
using Student_Management.Services.Payments;

namespace Student_Management.Services;

public sealed class ScheduleService : IScheduleService
{
    private readonly ApplicationDbContext _context;
    public ScheduleService(ApplicationDbContext context) => _context = context;

    public async Task<IReadOnlyList<ClassSchedule>> GetSchedulesAsync(int? classroomId = null, int? lecturerId = null, string? status = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ClassSchedules.Include(item => item.Classroom).Include(item => item.Course).Include(item => item.Lecturer).AsNoTracking();
        if (classroomId.HasValue) query = query.Where(item => item.ClassroomId == classroomId.Value);
        if (lecturerId.HasValue) query = query.Where(item => item.LecturerId == lecturerId.Value);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(item => item.Status == status);
        return await query.OrderBy(item => item.StudyDate ?? DateTime.MaxValue).ThenBy(item => item.StartTime).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ScheduleChangeRequest>> GetChangeRequestsAsync(int? lecturerId = null, string? status = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ScheduleChangeRequests.Include(item => item.Lecturer).Include(item => item.Classroom).Include(item => item.Course).Include(item => item.OriginalSchedule).AsNoTracking();
        if (lecturerId.HasValue) query = query.Where(item => item.LecturerId == lecturerId.Value);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(item => item.Status == status);
        return await query.OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
    }

    public async Task<ScheduleChangeRequest> CreateChangeRequestAsync(ScheduleChangeRequest request, CancellationToken cancellationToken = default)
    {
        request.Status = ClassSchedule.PendingStatus;
        request.CreatedAt = DateTime.UtcNow;
        _context.ScheduleChangeRequests.Add(request);
        await _context.SaveChangesAsync(cancellationToken);
        return request;
    }

    public async Task<bool> ApproveChangeRequestAsync(int requestId, CancellationToken cancellationToken = default)
    {
        var request = await _context.ScheduleChangeRequests.FirstOrDefaultAsync(item => item.Id == requestId, cancellationToken);
        if (request == null || request.Status != ClassSchedule.PendingStatus) return false;
        if (request.OriginalScheduleId.HasValue)
        {
            var schedule = await _context.ClassSchedules.FindAsync(new object[] { request.OriginalScheduleId.Value }, cancellationToken);
            if (schedule == null) { request.Status = ClassSchedule.CancelledStatus; }
            else ApplyRequest(schedule, request);
        }
        else
        {
            _context.ClassSchedules.Add(new ClassSchedule
            {
                ClassroomId = request.ClassroomId, CourseId = request.CourseId, LecturerId = request.LecturerId,
                DayOfWeek = request.DayOfWeek, StudyDate = request.StudyDate, StartTime = request.StartTime,
                EndTime = request.EndTime, Periods = request.Periods, Room = request.Room, Note = request.Note,
                Status = ClassSchedule.ApprovedStatus
            });
        }
        request.Status = ClassSchedule.ApprovedStatus;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> CancelChangeRequestAsync(int requestId, CancellationToken cancellationToken = default)
    {
        var request = await _context.ScheduleChangeRequests.FindAsync(new object[] { requestId }, cancellationToken);
        if (request == null) return false;
        request.Status = ClassSchedule.CancelledStatus;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task<ScheduleRegistrationRequest?> GetRegistrationRequestAsync(int id, CancellationToken cancellationToken = default) => _context.ScheduleRegistrationRequests.Include(item => item.Student).Include(item => item.Classroom).FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public async Task<ScheduleRegistrationRequest> CreateRegistrationRequestAsync(int studentId, int classroomId, CancellationToken cancellationToken = default)
    {
        var classroom = await _context.Classrooms.Include(item => item.Enrollments).FirstOrDefaultAsync(item => item.Id == classroomId, cancellationToken) ?? throw new InvalidOperationException("Classroom was not found.");
        if (classroom.Enrollments.Count >= classroom.MaxStudents) throw new InvalidOperationException("The class is full.");
        if (await _context.ClassEnrollments.AnyAsync(item => item.StudentId == studentId && item.ClassroomId == classroomId, cancellationToken)) throw new InvalidOperationException("The student is already enrolled.");
        if (await _context.ScheduleRegistrationRequests.AnyAsync(item => item.StudentId == studentId && item.ClassroomId == classroomId && (item.Status == ScheduleRegistrationRequest.PendingStatus || item.Status == ScheduleRegistrationRequest.ApprovedStatus), cancellationToken)) throw new InvalidOperationException("An active registration request already exists.");
        var request = new ScheduleRegistrationRequest { StudentId = studentId, ClassroomId = classroomId, Status = ScheduleRegistrationRequest.PendingStatus, CreatedAt = DateTime.UtcNow };
        _context.ScheduleRegistrationRequests.Add(request); await _context.SaveChangesAsync(cancellationToken); return request;
    }

    public async Task<bool> ApproveRegistrationAsync(int requestId, string? reviewedByUserId, CancellationToken cancellationToken = default)
    {
        var request = await _context.ScheduleRegistrationRequests.Include(item => item.Classroom).FirstOrDefaultAsync(item => item.Id == requestId, cancellationToken);
        if (request == null || request.Status != ScheduleRegistrationRequest.PendingStatus) return false;
        if (request.Classroom == null || await _context.ClassEnrollments.CountAsync(item => item.ClassroomId == request.ClassroomId, cancellationToken) >= request.Classroom.MaxStudents) return false;
        if (await _context.ClassEnrollments.AnyAsync(item => item.StudentId == request.StudentId && item.ClassroomId == request.ClassroomId, cancellationToken)) return false;
        request.Status = ScheduleRegistrationRequest.ApprovedStatus; request.ReviewedAt = DateTime.UtcNow; request.ReviewedByUserId = reviewedByUserId;
        _context.ClassEnrollments.Add(new ClassEnrollment { StudentId = request.StudentId, ClassroomId = request.ClassroomId, EnrolledDate = DateTime.UtcNow.Date });
        await _context.SaveChangesAsync(cancellationToken); return true;
    }

    public async Task<bool> CancelRegistrationAsync(int requestId, CancellationToken cancellationToken = default)
    {
        var request = await _context.ScheduleRegistrationRequests.FindAsync(new object[] { requestId }, cancellationToken);
        if (request == null || request.Status != ScheduleRegistrationRequest.PendingStatus) return false;
        request.Status = ScheduleRegistrationRequest.CancelledStatus; await _context.SaveChangesAsync(cancellationToken); return true;
    }

    private static void ApplyRequest(ClassSchedule schedule, ScheduleChangeRequest request)
    {
        schedule.ClassroomId = request.ClassroomId; schedule.CourseId = request.CourseId; schedule.LecturerId = request.LecturerId;
        schedule.DayOfWeek = request.DayOfWeek; schedule.StudyDate = request.StudyDate; schedule.StartTime = request.StartTime;
        schedule.EndTime = request.EndTime; schedule.Periods = request.Periods; schedule.Room = request.Room; schedule.Note = request.Note;
        schedule.Status = ClassSchedule.ApprovedStatus;
    }
}

public sealed class TuitionService : ITuitionService
{
    private readonly ApplicationDbContext _context;
    private readonly IReadOnlyDictionary<string, IPaymentStrategy> _paymentStrategies;

    public TuitionService(ApplicationDbContext context, IEnumerable<IPaymentStrategy> paymentStrategies)
    {
        _context = context;
        _paymentStrategies = paymentStrategies.ToDictionary(strategy => strategy.PaymentMethod, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<TuitionInvoice>> GetInvoicesAsync(int? studentId = null, string? search = null, string? termName = null, string? status = null, CancellationToken cancellationToken = default)
    {
        var query = _context.TuitionInvoices.Include(item => item.Student).Include(item => item.Payments).AsNoTracking();
        if (studentId.HasValue) query = query.Where(item => item.StudentId == studentId.Value);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(item => item.Student!.StudentCode.Contains(search) || item.Student.FullName.Contains(search));
        if (!string.IsNullOrWhiteSpace(termName)) query = query.Where(item => item.TermName == termName);
        query = status switch { "Unpaid" => query.Where(item => item.PaidAmount <= 0), "Partial" => query.Where(item => item.PaidAmount > 0 && item.PaidAmount < item.TotalAmount), "Paid" => query.Where(item => item.PaidAmount >= item.TotalAmount), _ => query };
        return await query.OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
    }

    public Task<TuitionInvoice?> GetInvoiceAsync(int id, bool includePayments = false, CancellationToken cancellationToken = default)
    {
        IQueryable<TuitionInvoice> query = _context.TuitionInvoices.Include(item => item.Student);
        if (includePayments) query = query.Include(item => item.Payments);
        return query.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
    }

    public async Task<TuitionInvoice> CreateInvoiceAsync(TuitionInvoice invoice, CancellationToken cancellationToken = default)
    {
        if (await _context.TuitionInvoices.AnyAsync(item => item.StudentId == invoice.StudentId && item.TermName == invoice.TermName, cancellationToken)) throw new InvalidOperationException("An invoice already exists for this student and term.");
        invoice.TermName = invoice.TermName.Trim(); invoice.Note = Normalize(invoice.Note); _context.TuitionInvoices.Add(invoice); await _context.SaveChangesAsync(cancellationToken); return invoice;
    }

    public async Task<bool> DeleteInvoiceAsync(int id, CancellationToken cancellationToken = default) { var invoice = await _context.TuitionInvoices.FindAsync(new object[] { id }, cancellationToken); if (invoice == null) return false; _context.TuitionInvoices.Remove(invoice); await _context.SaveChangesAsync(cancellationToken); return true; }

    public async Task<PaymentProcessingResult> AddPaymentAsync(int invoiceId, decimal amount, string paymentMethod, string? note = null, CancellationToken cancellationToken = default)
    {
        var invoice = await _context.TuitionInvoices.FindAsync(new object[] { invoiceId }, cancellationToken);
        if (invoice == null) return PaymentProcessingResult.Failure("The tuition invoice was not found.");
        if (amount <= 0) return PaymentProcessingResult.Failure("Payment amount must be greater than zero.");
        if (amount > invoice.RemainingAmount) return PaymentProcessingResult.Failure("Payment cannot exceed the remaining amount.");
        if (!_paymentStrategies.TryGetValue(paymentMethod?.Trim() ?? string.Empty, out var strategy))
            return PaymentProcessingResult.Failure("The selected payment method is not supported.");

        var strategyResult = await strategy.ProcessAsync(invoice, amount, note, cancellationToken);
        if (!strategyResult.IsValid) return PaymentProcessingResult.Failure(strategyResult.ErrorMessage!);

        var payment = new TuitionPayment
        {
            InvoiceId = invoiceId,
            Amount = amount,
            PaymentMethod = strategy.PaymentMethod,
            Note = strategyResult.NormalizedNote,
            PaidAt = DateTime.UtcNow
        };
        invoice.PaidAmount += amount;
        _context.TuitionPayments.Add(payment);
        await _context.SaveChangesAsync(cancellationToken);
        return PaymentProcessingResult.Success(payment);
    }

    public Task<IReadOnlyList<TuitionPayment>> GetPaymentsAsync(int invoiceId, CancellationToken cancellationToken = default) => _context.TuitionPayments.Where(item => item.InvoiceId == invoiceId).OrderByDescending(item => item.PaidAt).AsNoTracking().ToListAsync(cancellationToken).ContinueWith(task => (IReadOnlyList<TuitionPayment>)task.Result, cancellationToken);
    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
