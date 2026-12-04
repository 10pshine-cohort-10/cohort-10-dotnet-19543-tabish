using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Api.Models;

namespace TaskManagement.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>()
            .HasIndex(user => user.NormalizedEmail)
            .HasDatabaseName("EmailIndex")
            .IsUnique()
            .HasFilter("[NormalizedEmail] IS NOT NULL");

        builder.Entity<ApplicationUser>().HasQueryFilter(user => !user.IsDeleted);
        builder.Entity<ApplicationUser>().Property(user => user.IsDeleted).HasDefaultValue(false);

        builder.Entity<TaskItem>().HasQueryFilter(task => !task.IsDeleted);
        builder.Entity<TaskItem>().Property(task => task.IsDeleted).HasDefaultValue(false);

        // Optional relationships keep active tasks visible when a related user is filtered out.
        builder.Entity<TaskItem>()
            .HasOne(task => task.AssignedUser)
            .WithMany()
            .HasForeignKey(task => task.AssignedUserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.Entity<TaskItem>()
            .HasOne(task => task.CreatedByUser)
            .WithMany()
            .HasForeignKey(task => task.CreatedByUserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
