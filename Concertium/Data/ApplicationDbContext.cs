using Concertium.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Concertium.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<Artist>(entity =>
            {
                entity.ToTable(nameof(Artist));
                entity.HasOne(a => a.UserProfile)
                    .WithMany()
                    .HasForeignKey(a => a.UserProfileId);
            });

            builder.Entity<ApplicationUser>()
                .HasIndex(b => b.Email)
                .IsUnique();

            builder.Entity<Venue>(entity =>
            {
                entity.HasOne(v => v.OriginalVenue)
                    .WithMany(v => v.SuggestedEdits)
                    .HasForeignKey(v => v.OriginalVenueId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<Performance>(entity =>
            {
                entity.HasOne(p => p.OriginalPerformance)
                    .WithMany(p => p.SuggestedEdits)
                    .HasForeignKey(p => p.OriginalPerformanceId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(p => p.Venue)
                    .WithMany(v => v.Performances)
                    .HasForeignKey(p => p.VenueId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasMany(p => p.Artists)
                    .WithMany(a => a.Performances)
                    .UsingEntity(j => j.ToTable("PerformanceArtists"));
            });

            builder.Entity<PerformanceRecording>(entity =>
            {
                entity.HasOne(r => r.Performance)
                    .WithMany(p => p.Recordings)
                    .HasForeignKey(r => r.PerformanceId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(r => r.UploadedByUser)
                    .WithMany()
                    .HasForeignKey(r => r.UploadedByUserId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            builder.Entity<Report>(entity =>
            {
                entity.HasOne(r => r.Performance)
                    .WithMany()
                    .HasForeignKey(r => r.PerformanceId)
                    .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(r => r.Artist)
                    .WithMany()
                    .HasForeignKey(r => r.ArtistId)
                    .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(r => r.Venue)
                    .WithMany()
                    .HasForeignKey(r => r.VenueId)
                    .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(r => r.Recording)
                    .WithMany()
                    .HasForeignKey(r => r.RecordingId)
                    .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(r => r.ReporterUser)
                    .WithMany()
                    .HasForeignKey(r => r.ReporterUserId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(r => r.ResolvedByUser)
                    .WithMany()
                    .HasForeignKey(r => r.ResolvedByUserId)
                    .OnDelete(DeleteBehavior.NoAction);
            });

            builder.Entity<ArtistClaim>(entity =>
            {
                entity.HasOne(c => c.Artist)
                    .WithMany()
                    .HasForeignKey(c => c.ArtistId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(c => c.ClaimantUser)
                    .WithMany()
                    .HasForeignKey(c => c.ClaimantUserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }

        public DbSet<Artist> Artists { get; set; }
        public DbSet<Venue> Venues { get; set; }
        public DbSet<Performance> Performances { get; set; }
        public DbSet<PerformanceRecording> PerformanceRecordings { get; set; }
        public DbSet<Report> Reports { get; set; }
        public DbSet<ArtistClaim> ArtistClaims { get; set; }
    }
}
