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

            builder.Entity<Artist>().ToTable(nameof(Artist));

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

        }

        public DbSet<Artist> Artists { get; set; }
        public DbSet<Venue> Venues { get; set; }
    }
}
