using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using OpsPilot.Api.Auth;
using Microsoft.EntityFrameworkCore;
using OpsPilot.Api.Models;

namespace OpsPilot.Api.Data;

public class OpsPilotDbContext(DbContextOptions<OpsPilotDbContext> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<AuthSession> AuthSessions => Set<AuthSession>();

    public DbSet<ProjectItem> Projects => Set<ProjectItem>();

    public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();

    public DbSet<IssueItem> Issues => Set<IssueItem>();
    public DbSet<RiskItem> Risks => Set<RiskItem>();

    public DbSet<GovernanceReview> GovernanceReviews => Set<GovernanceReview>();
    public DbSet<GovernanceDecision> GovernanceDecisions => Set<GovernanceDecision>();
    public DbSet<GovernanceAction> GovernanceActions => Set<GovernanceAction>();
    public DbSet<GovernanceHistory> GovernanceHistory => Set<GovernanceHistory>();
    public DbSet<ReleaseRecord> Releases => Set<ReleaseRecord>();
    public DbSet<ReleaseApproval> ReleaseApprovals => Set<ReleaseApproval>();
    public DbSet<ReleaseHistory> ReleaseHistory => Set<ReleaseHistory>();
    public DbSet<WorkTask> Tasks => Set<WorkTask>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<ReleaseRecord>().HasOne(r => r.Project).WithMany().HasForeignKey(r => r.ProjectItemId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ReleaseRecord>().HasOne(r => r.Owner).WithMany().HasForeignKey(r => r.OwnerId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ReleaseRecord>().HasOne(r => r.CreatedByUser).WithMany().HasForeignKey(r => r.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ReleaseRecord>().HasOne(r => r.RequestedByUser).WithMany().HasForeignKey(r => r.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ReleaseRecord>().HasIndex(r => new { r.ProjectItemId, r.Version }).IsUnique();
        modelBuilder.Entity<ReleaseRecord>().HasIndex(r => new { r.ProjectItemId, r.Status, r.PlannedDate });
        modelBuilder.Entity<ReleaseTask>().HasKey(l => new { l.ReleaseRecordId, l.WorkTaskId });
        modelBuilder.Entity<ReleaseTask>().HasOne(l => l.Release).WithMany(r => r.Tasks).HasForeignKey(l => l.ReleaseRecordId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ReleaseTask>().HasOne(l => l.Task).WithMany().HasForeignKey(l => l.WorkTaskId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ReleaseIssue>().HasKey(l => new { l.ReleaseRecordId, l.IssueItemId });
        modelBuilder.Entity<ReleaseIssue>().HasOne(l => l.Release).WithMany(r => r.Issues).HasForeignKey(l => l.ReleaseRecordId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ReleaseIssue>().HasOne(l => l.Issue).WithMany().HasForeignKey(l => l.IssueItemId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ReleaseRisk>().HasKey(l => new { l.ReleaseRecordId, l.RiskItemId });
        modelBuilder.Entity<ReleaseRisk>().HasOne(l => l.Release).WithMany(r => r.Risks).HasForeignKey(l => l.ReleaseRecordId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ReleaseRisk>().HasOne(l => l.Risk).WithMany().HasForeignKey(l => l.RiskItemId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ReleaseApproval>().HasOne(a => a.Release).WithMany(r => r.Approvals).HasForeignKey(a => a.ReleaseRecordId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ReleaseApproval>().HasOne(a => a.Approver).WithMany().HasForeignKey(a => a.ApproverId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ReleaseApproval>().HasOne(a => a.RequestedByUser).WithMany().HasForeignKey(a => a.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ReleaseApproval>().HasOne(a => a.DecidedByUser).WithMany().HasForeignKey(a => a.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ReleaseApproval>().HasIndex(a => new { a.ReleaseRecordId, a.Round, a.Slot }).IsUnique();
        modelBuilder.Entity<ReleaseApproval>().HasIndex(a => new { a.ReleaseRecordId, a.Round, a.ApproverId }).IsUnique();
        modelBuilder.Entity<ReleaseHistory>().HasOne(h => h.Release).WithMany(r => r.History).HasForeignKey(h => h.ReleaseRecordId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ReleaseHistory>().HasOne(h => h.Actor).WithMany().HasForeignKey(h => h.ActorId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ReleaseHistory>().HasIndex(h => new { h.ReleaseRecordId, h.OccurredAtUtc });
        modelBuilder.Entity<GovernanceReview>().HasOne(r => r.Project).WithMany().HasForeignKey(r => r.ProjectItemId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<GovernanceReview>().HasOne(r => r.Owner).WithMany().HasForeignKey(r => r.OwnerId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<GovernanceReview>().HasOne(r => r.CreatedByUser).WithMany().HasForeignKey(r => r.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<GovernanceReview>().HasIndex(r => new { r.ProjectItemId, r.Status, r.ScheduledDate });
        modelBuilder.Entity<GovernanceParticipant>().HasKey(p => new { p.GovernanceReviewId, p.UserId });
        modelBuilder.Entity<GovernanceParticipant>().HasOne(p => p.Review).WithMany(r => r.Participants).HasForeignKey(p => p.GovernanceReviewId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<GovernanceParticipant>().HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<GovernanceDecision>().HasOne(d => d.Review).WithMany(r => r.Decisions).HasForeignKey(d => d.GovernanceReviewId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<GovernanceDecision>().HasOne(d => d.DecisionMaker).WithMany().HasForeignKey(d => d.DecisionMakerId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<GovernanceDecision>().HasOne(d => d.WorkTask).WithMany().HasForeignKey(d => d.WorkTaskId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<GovernanceDecision>().HasOne(d => d.Issue).WithMany().HasForeignKey(d => d.IssueItemId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<GovernanceDecision>().HasOne(d => d.Risk).WithMany().HasForeignKey(d => d.RiskItemId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<GovernanceAction>().HasOne(a => a.Review).WithMany(r => r.Actions).HasForeignKey(a => a.GovernanceReviewId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<GovernanceAction>().HasOne(a => a.Owner).WithMany().HasForeignKey(a => a.OwnerId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<GovernanceAction>().HasOne(a => a.WorkTask).WithMany().HasForeignKey(a => a.WorkTaskId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<GovernanceAction>().HasOne(a => a.Issue).WithMany().HasForeignKey(a => a.IssueItemId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<GovernanceAction>().HasOne(a => a.Risk).WithMany().HasForeignKey(a => a.RiskItemId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<GovernanceAction>().HasIndex(a => new { a.GovernanceReviewId, a.Status, a.DueDate });
        modelBuilder.Entity<GovernanceHistory>().HasOne(h => h.Review).WithMany(r => r.History).HasForeignKey(h => h.GovernanceReviewId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<GovernanceHistory>().HasOne(h => h.Actor).WithMany().HasForeignKey(h => h.ActorId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<GovernanceHistory>().HasIndex(h => new { h.GovernanceReviewId, h.OccurredAtUtc });
        modelBuilder.Entity<IssueItem>().HasOne(i => i.Project).WithMany().HasForeignKey(i => i.ProjectItemId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<IssueItem>().HasOne(i => i.WorkTask).WithMany().HasForeignKey(i => i.WorkTaskId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<IssueItem>().HasOne(i => i.Assignee).WithMany().HasForeignKey(i => i.AssigneeId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<IssueItem>().HasOne(i => i.Reporter).WithMany().HasForeignKey(i => i.ReporterId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<IssueItem>().HasIndex(i => new { i.ProjectItemId, i.Status, i.Severity, i.Priority });
        modelBuilder.Entity<RiskItem>().HasOne(r => r.Project).WithMany().HasForeignKey(r => r.ProjectItemId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<RiskItem>().HasOne(r => r.WorkTask).WithMany().HasForeignKey(r => r.WorkTaskId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<RiskItem>().HasOne(r => r.Owner).WithMany().HasForeignKey(r => r.OwnerId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<RiskItem>().HasOne(r => r.CreatedByUser).WithMany().HasForeignKey(r => r.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<RiskItem>().Property(r => r.Score).HasComputedColumnSql("[Probability] * [Impact]", stored: true);
        modelBuilder.Entity<RiskItem>().ToTable(t => { t.HasCheckConstraint("CK_Risks_Probability", "[Probability] BETWEEN 1 AND 5"); t.HasCheckConstraint("CK_Risks_Impact", "[Impact] BETWEEN 1 AND 5"); });
        modelBuilder.Entity<RiskItem>().HasIndex(r => new { r.ProjectItemId, r.Status, r.Score });
        modelBuilder.Entity<ProjectMember>().HasKey(m => new { m.ProjectItemId, m.UserId });
        modelBuilder.Entity<ProjectMember>().HasOne(m => m.Project).WithMany(p => p.Members).HasForeignKey(m => m.ProjectItemId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ProjectMember>().HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WorkTask>().HasOne(t => t.Assignee).WithMany().HasForeignKey(t => t.AssigneeId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WorkTask>().HasOne(t => t.CreatedByUser).WithMany().HasForeignKey(t => t.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WorkTask>().HasIndex(t => new { t.ProjectItemId, t.IsArchived, t.Status });
        modelBuilder.Entity<AuthSession>().HasKey(s => s.Id);
        modelBuilder.Entity<AuthSession>().Property(s => s.Id).HasMaxLength(32);
        modelBuilder.Entity<AuthSession>().HasOne(s => s.User).WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<AuthSession>().HasIndex(s => s.ExpiresAtUtc);

        modelBuilder.Entity<ProjectItem>()
            .HasMany(project => project.Tasks)
            .WithOne(task => task.Project)
            .HasForeignKey(task => task.ProjectItemId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ProjectItem>()
            .HasIndex(project => project.Name);
    }
}





