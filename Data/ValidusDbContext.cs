using Microsoft.EntityFrameworkCore;
using System.Reflection.Emit;
using ValidusWeb.Models;

namespace ValidusWeb.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> opt) : base(opt) { }

        public DbSet<User> Users => Set<User>();
        public DbSet<Document> Documents => Set<Document>();
        public DbSet<DocumentType> DocumentTypes => Set<DocumentType>();
        public DbSet<DocumentTypeFieldsGen> DocumentTypeFieldsGen => Set<DocumentTypeFieldsGen>();
        public DbSet<DocumentFieldValue> DocumentFieldValues => Set<DocumentFieldValue>();
        public DbSet<DocumentFieldRawValue> DocumentFieldRawValues { get; set; }
        public DbSet<DocumentValidation> DocumentValidations { get; set; }
      
        public DbSet<ExportLog> ExportLogs { get; set; }

        protected override void OnModelCreating(ModelBuilder mb)
        {
            base.OnModelCreating(mb);

            // =========================
            // 1️⃣ Tablo Eşleştirmeleri
            // =========================
            mb.Entity<User>().ToTable("Users", "dbo");
            mb.Entity<Document>().ToTable("Documents", "dbo");
            mb.Entity<DocumentType>().ToTable("DocumentTypes", "dbo");
            mb.Entity<DocumentTypeFieldsGen>().ToTable("DocumentTypeFieldsGen", "dbo");
            mb.Entity<DocumentFieldValue>().ToTable("DocumentFieldValues", "dbo");
            mb.Entity<DocumentFieldRawValue>().ToTable("DocumentFieldRawValues", "dbo");
            mb.Entity<DocumentValidation>().ToTable("DocumentValidations", "dbo");
            mb.Entity<ExportLog>().ToTable("ExportLogs", "dbo");

            // =========================
            // 2️⃣ Anahtarlar
            // =========================
            mb.Entity<User>().HasKey(x => x.Id);
            mb.Entity<Document>().HasKey(x => x.Id);
            mb.Entity<DocumentType>().HasKey(x => x.Id);
            mb.Entity<DocumentTypeFieldsGen>().HasKey(x => x.Id);
            mb.Entity<DocumentFieldValue>().HasKey(x => x.Id);
            mb.Entity<DocumentFieldRawValue>().HasKey(x => x.Id);
            mb.Entity<DocumentValidation>().HasKey(x => x.Id);
            mb.Entity<ExportLog>().HasKey(x => x.Id);

            // =========================
            // 3️⃣ Global Query Filter'lar
            // =========================
            mb.Entity<Document>().HasQueryFilter(d => !d.IsDeleted);

            mb.Entity<DocumentFieldRawValue>()
                .HasQueryFilter(x => !x.Document.IsDeleted);

            mb.Entity<DocumentValidation>()
                .HasQueryFilter(x => !x.Document.IsDeleted);

            mb.Entity<ExportLog>()
                .HasQueryFilter(x => !x.IsDeleted && !x.Document.IsDeleted);

            // =========================
            // 4️⃣ İlişkiler
            // =========================
            mb.Entity<Document>()
                .HasOne(d => d.User)
                .WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            mb.Entity<DocumentFieldValue>()
                .HasOne(d => d.Document)
                .WithMany()
                .HasForeignKey(d => d.DocumentId)
                .IsRequired(false); // opsiyonel ilişki

            // =========================
            // 5️⃣ Index'ler
            // =========================
            mb.Entity<Document>().HasIndex(d => new { d.DocumentTypeId, d.Status });
            mb.Entity<DocumentType>().HasIndex(x => new { x.IntellivusDocTypeID, x.Language });
            mb.Entity<DocumentType>().HasIndex(x => x.Name);
            mb.Entity<User>().HasIndex(u => u.Username).IsUnique();
            mb.Entity<User>().HasIndex(u => u.Email);

            // =========================
            // 6️⃣ User Özellikleri
            // =========================
            mb.Entity<User>(e =>
            {
                e.Property(x => x.Username).IsRequired();
                e.Property(x => x.PasswordHash).IsRequired();
                e.Property(x => x.Email).IsRequired();
                e.Property(x => x.FullName).IsRequired();
                e.Property(x => x.Role).IsRequired();
                e.Property(x => x.IsActive).ValueGeneratedNever();
                e.Property(x => x.IsAdmin).ValueGeneratedNever();
                e.Property(x => x.CreatedDate).HasDefaultValueSql("GETUTCDATE()");
            });

            // =========================
            // 7️⃣ DocumentValidation Özellikleri
            // =========================
            mb.Entity<DocumentValidation>(entity =>
            {
                entity.Property(e => e.FieldName)
                      .HasColumnType("nvarchar(max)")
                      .IsRequired();

                entity.Property(e => e.Value)
                      .HasColumnType("nvarchar(max)")
                      .IsRequired();
            });
        }

    }
}
