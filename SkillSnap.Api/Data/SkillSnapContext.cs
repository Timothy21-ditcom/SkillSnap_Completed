using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SkillSnap.Api.Models;

namespace SkillSnap.Api.Data;

public class SkillSnapContext : IdentityDbContext<ApplicationUser>
{
    public SkillSnapContext(DbContextOptions<SkillSnapContext> options)
        : base(options)
    {
    }

    public DbSet<PortfolioUser> PortfolioUsers { get; set; } = null!;

    public DbSet<Project> Projects { get; set; } = null!;

    public DbSet<Skill> Skills { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>()
            .HasOne(user => user.PortfolioUser)
            .WithOne()
            .HasForeignKey<ApplicationUser>(user => user.PortfolioUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}