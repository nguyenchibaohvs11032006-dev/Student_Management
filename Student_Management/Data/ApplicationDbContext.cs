using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Student_Management.Models;

namespace Student_Management.Data
{
    public class ApplicationDbContext : IdentityDbContext<IdentityUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Student> Students => Set<Student>();
        public DbSet<Lecturer> Lecturers => Set<Lecturer>();
        public DbSet<Department> Departments => Set<Department>();
        public DbSet<Course> Courses => Set<Course>();
        public DbSet<Classroom> Classrooms => Set<Classroom>();
        public DbSet<ClassEnrollment> ClassEnrollments => Set<ClassEnrollment>();
        public DbSet<ScheduleRegistrationRequest> ScheduleRegistrationRequests => Set<ScheduleRegistrationRequest>();
        public DbSet<ClassSchedule> ClassSchedules => Set<ClassSchedule>();
        public DbSet<ScheduleChangeRequest> ScheduleChangeRequests => Set<ScheduleChangeRequest>();
        public DbSet<LecturerCourse> LecturerCourses => Set<LecturerCourse>();
        public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
        public DbSet<TuitionInvoice> TuitionInvoices => Set<TuitionInvoice>();
        public DbSet<TuitionPayment> TuitionPayments => Set<TuitionPayment>();
        public DbSet<StudentGrade> StudentGrades => Set<StudentGrade>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<Student>()
                .HasIndex(student => student.StudentCode)
                .IsUnique();

            builder.Entity<Lecturer>()
                .HasIndex(lecturer => lecturer.LecturerCode)
                .IsUnique();

            builder.Entity<Department>()
                .HasIndex(department => department.Code)
                .IsUnique();

            builder.Entity<Course>()
                .HasIndex(course => course.CourseCode)
                .IsUnique();

            builder.Entity<Course>()
                .Property(course => course.MaxAbsencePercent)
                .HasPrecision(5, 2);

            builder.Entity<TuitionInvoice>()
                .Property(invoice => invoice.TotalAmount)
                .HasPrecision(18, 2);

            builder.Entity<TuitionInvoice>()
                .Property(invoice => invoice.PaidAmount)
                .HasPrecision(18, 2);

            builder.Entity<TuitionPayment>()
                .Property(payment => payment.Amount)
                .HasPrecision(18, 2);

            builder.Entity<TuitionInvoice>()
                .HasIndex(invoice => new { invoice.StudentId, invoice.TermName })
                .IsUnique();

            builder.Entity<Classroom>()
                .HasIndex(classroom => classroom.ClassCode)
                .IsUnique();

            builder.Entity<ClassEnrollment>()
                .HasIndex(enrollment => new { enrollment.ClassroomId, enrollment.StudentId })
                .IsUnique();

            builder.Entity<StudentGrade>()
                .HasIndex(grade => new { grade.StudentId, grade.CourseId, grade.ClassroomId })
                .IsUnique();

            builder.Entity<StudentGrade>()
                .Property(grade => grade.Result)
                .HasConversion<string>()
                .HasMaxLength(20);

            builder.Entity<StudentGrade>()
                .HasOne(grade => grade.Student)
                .WithMany()
                .HasForeignKey(grade => grade.StudentId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<StudentGrade>()
                .HasOne(grade => grade.Course)
                .WithMany()
                .HasForeignKey(grade => grade.CourseId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<StudentGrade>()
                .HasOne(grade => grade.Classroom)
                .WithMany()
                .HasForeignKey(grade => grade.ClassroomId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<StudentGrade>()
                .HasOne(grade => grade.UpdatedByUser)
                .WithMany()
                .HasForeignKey(grade => grade.UpdatedByUserId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Entity<ScheduleRegistrationRequest>()
                .HasIndex(request => new { request.StudentId, request.ClassroomId, request.Status });

            builder.Entity<ScheduleRegistrationRequest>()
                .HasOne(request => request.Student)
                .WithMany()
                .HasForeignKey(request => request.StudentId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<ScheduleRegistrationRequest>()
                .HasOne(request => request.Classroom)
                .WithMany()
                .HasForeignKey(request => request.ClassroomId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<ScheduleRegistrationRequest>()
                .HasOne(request => request.ReviewedByUser)
                .WithMany()
                .HasForeignKey(request => request.ReviewedByUserId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Entity<LecturerCourse>()
                .HasKey(item => new { item.LecturerId, item.CourseId });

            builder.Entity<AttendanceRecord>()
                .HasIndex(item => new { item.ClassroomId, item.ClassScheduleId, item.StudentId, item.AttendanceDate });

            builder.Entity<ScheduleChangeRequest>()
                .HasIndex(item => new { item.LecturerId, item.Status });

            builder.Entity<Student>()
                .HasOne(student => student.User)
                .WithMany()
                .HasForeignKey(student => student.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Entity<ScheduleChangeRequest>()
                .HasOne(item => item.Lecturer)
                .WithMany()
                .HasForeignKey(item => item.LecturerId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ScheduleChangeRequest>()
                .HasOne(item => item.OriginalSchedule)
                .WithMany()
                .HasForeignKey(item => item.OriginalScheduleId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Entity<ScheduleChangeRequest>()
                .HasOne(item => item.Classroom)
                .WithMany()
                .HasForeignKey(item => item.ClassroomId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ScheduleChangeRequest>()
                .HasOne(item => item.Course)
                .WithMany()
                .HasForeignKey(item => item.CourseId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Lecturer>()
                .HasOne(lecturer => lecturer.DepartmentReference)
                .WithMany(department => department.Lecturers)
                .HasForeignKey(lecturer => lecturer.DepartmentId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Entity<Lecturer>()
                .HasOne(lecturer => lecturer.User)
                .WithMany()
                .HasForeignKey(lecturer => lecturer.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Entity<Course>()
                .HasOne(course => course.Lecturer)
                .WithMany(lecturer => lecturer.Courses)
                .HasForeignKey(course => course.LecturerId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ClassEnrollment>()
                .HasOne(enrollment => enrollment.Classroom)
                .WithMany(classroom => classroom.Enrollments)
                .HasForeignKey(enrollment => enrollment.ClassroomId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<ClassEnrollment>()
                .HasOne(enrollment => enrollment.Student)
                .WithMany()
                .HasForeignKey(enrollment => enrollment.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ClassSchedule>()
                .HasOne(schedule => schedule.Classroom)
                .WithMany(classroom => classroom.Schedules)
                .HasForeignKey(schedule => schedule.ClassroomId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<ClassSchedule>()
                .HasOne(schedule => schedule.Course)
                .WithMany()
                .HasForeignKey(schedule => schedule.CourseId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ClassSchedule>()
                .HasOne(schedule => schedule.Lecturer)
                .WithMany()
                .HasForeignKey(schedule => schedule.LecturerId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Entity<LecturerCourse>()
                .HasOne(item => item.Lecturer)
                .WithMany(lecturer => lecturer.LecturerCourses)
                .HasForeignKey(item => item.LecturerId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<LecturerCourse>()
                .HasOne(item => item.Course)
                .WithMany(course => course.LecturerCourses)
                .HasForeignKey(item => item.CourseId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<AttendanceRecord>()
                .HasOne(item => item.Classroom)
                .WithMany()
                .HasForeignKey(item => item.ClassroomId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<AttendanceRecord>()
                .HasOne(item => item.ClassSchedule)
                .WithMany()
                .HasForeignKey(item => item.ClassScheduleId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Entity<AttendanceRecord>()
                .HasOne(item => item.Student)
                .WithMany()
                .HasForeignKey(item => item.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TuitionInvoice>()
                .HasOne(invoice => invoice.Student)
                .WithMany()
                .HasForeignKey(invoice => invoice.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TuitionPayment>()
                .HasOne(payment => payment.Invoice)
                .WithMany(invoice => invoice.Payments)
                .HasForeignKey(payment => payment.InvoiceId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}