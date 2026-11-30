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
        public DbSet<Course> Courses => Set<Course>();
        public DbSet<Classroom> Classrooms => Set<Classroom>();
        public DbSet<ClassEnrollment> ClassEnrollments => Set<ClassEnrollment>();
        public DbSet<ClassSchedule> ClassSchedules => Set<ClassSchedule>();
        public DbSet<LecturerCourse> LecturerCourses => Set<LecturerCourse>();
        public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<Student>()
                .HasIndex(student => student.StudentCode)
                .IsUnique();

            builder.Entity<Lecturer>()
                .HasIndex(lecturer => lecturer.LecturerCode)
                .IsUnique();

            builder.Entity<Course>()
                .HasIndex(course => course.CourseCode)
                .IsUnique();

            builder.Entity<Course>()
                .Property(course => course.MaxAbsencePercent)
                .HasPrecision(5, 2);

            builder.Entity<ClassEnrollment>()
                .Property(enrollment => enrollment.AbsencePercent)
                .HasPrecision(5, 2);

            builder.Entity<Classroom>()
                .HasIndex(classroom => classroom.ClassCode)
                .IsUnique();

            builder.Entity<ClassEnrollment>()
                .HasIndex(enrollment => new { enrollment.ClassroomId, enrollment.StudentId })
                .IsUnique();

            builder.Entity<LecturerCourse>()
                .HasKey(item => new { item.LecturerId, item.CourseId });

            builder.Entity<AttendanceRecord>()
                .HasIndex(item => new { item.ClassroomId, item.ClassScheduleId, item.StudentId, item.AttendanceDate });

            builder.Entity<Student>()
                .HasOne(student => student.User)
                .WithMany()
                .HasForeignKey(student => student.UserId)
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

            builder.Entity<Classroom>()
                .HasOne(classroom => classroom.Course)
                .WithMany()
                .HasForeignKey(classroom => classroom.CourseId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Classroom>()
                .HasOne(classroom => classroom.Lecturer)
                .WithMany()
                .HasForeignKey(classroom => classroom.LecturerId)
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
        }
    }
}