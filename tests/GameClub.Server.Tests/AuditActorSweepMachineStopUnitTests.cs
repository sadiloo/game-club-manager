using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server.Tests;

/// <summary>
/// DB-free actor attribution for Issue #14 / 053. Host=invalid.invalid so Stage
/// only inspects the change tracker (M1–M7).
/// </summary>
public sealed class AuditActorSweepMachineStopUnitTests
{
    [Fact]
    public void operator_user_writes_operator_kind_and_user_id()
    {
        var userId = Guid.NewGuid();
        var (db, audit, _, _) = Create(userId);

        audit.Stage("session.start", new { sessionId = Guid.NewGuid() });

        var row = Assert.Single(db.AuditLog.Local);
        Assert.Equal(userId, row.ActorUserId);
        Assert.Equal("operator", row.ActorKind);
    }

    [Fact]
    public void operator_user_wins_over_ambient_machine_key()
    {
        var userId = Guid.NewGuid();
        var (db, audit, _, actor) = Create(userId);
        using var _ = actor.BeginScope("machine-key");

        audit.Stage("session.stop", new { reason = "stop" });

        var row = Assert.Single(db.AuditLog.Local);
        Assert.Equal(userId, row.ActorUserId);
        Assert.Equal("operator", row.ActorKind);
    }

    [Fact]
    public void ambient_system_writes_system_kind_and_null_user()
    {
        var (db, audit, _, actor) = Create(userId: null);
        using var _ = actor.BeginScope("system");

        audit.Stage("session.stop", new { reason = "auto-close" });

        var row = Assert.Single(db.AuditLog.Local);
        Assert.Null(row.ActorUserId);
        Assert.Equal("system", row.ActorKind);
    }

    [Fact]
    public void unknown_or_operator_ambient_token_without_user_stays_null()
    {
        var (db, audit, _, actor) = Create(userId: null);
        using (actor.BeginScope("operator"))
        {
            audit.Stage("session.stop", new { reason = "stop" });
        }

        using (actor.BeginScope("unknown"))
        {
            audit.Stage("session.start", new { sessionId = Guid.NewGuid() });
        }

        Assert.All(db.AuditLog.Local, row =>
        {
            Assert.Null(row.ActorUserId);
            Assert.Null(row.ActorKind);
        });
    }

    [Fact]
    public void missing_user_and_ambient_kind_leaves_actor_null()
    {
        var (db, audit, _, _) = Create(userId: null);

        audit.Stage("user.login_locked", new { userId = Guid.NewGuid() });

        var row = Assert.Single(db.AuditLog.Local);
        Assert.Null(row.ActorUserId);
        Assert.Null(row.ActorKind);
    }

    [Fact]
    public void begin_scope_dispose_restores_previous_kind()
    {
        var actor = new AuditActorContext();
        using (actor.BeginScope("system"))
        {
            Assert.Equal("system", actor.NonOperatorKind);
        }

        Assert.Null(actor.NonOperatorKind);
    }

    [Fact]
    public void nested_begin_scope_restores_outer_kind()
    {
        var actor = new AuditActorContext();
        using (actor.BeginScope("system"))
        {
            using (actor.BeginScope("machine-key"))
            {
                Assert.Equal("machine-key", actor.NonOperatorKind);
            }

            Assert.Equal("system", actor.NonOperatorKind);
        }

        Assert.Null(actor.NonOperatorKind);
    }

    [Fact]
    public void stage_after_scope_dispose_does_not_keep_ambient_kind()
    {
        var (db, audit, _, actor) = Create(userId: null);
        using (actor.BeginScope("machine-key"))
        {
            audit.Stage("session.stop", new { reason = "stop" });
        }

        audit.Stage("session.start", new { sessionId = Guid.NewGuid() });

        var rows = db.AuditLog.Local.OrderBy(r => r.Action).ToList();
        Assert.Equal("machine-key", rows.Single(r => r.Action == "session.stop").ActorKind);
        Assert.Null(rows.Single(r => r.Action == "session.start").ActorKind);
    }

    private static (AppDbContext Db, AuditService Audit, OperatorContext Operator, AuditActorContext Actor) Create(Guid? userId)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=invalid.invalid;Database=gameclub_test_audit_actor_unused;Username=x;Password=x")
            .Options;
        var db = new AppDbContext(options);
        var context = new OperatorContext { UserId = userId };
        var actor = new AuditActorContext();
        var audit = new AuditService(db, new TestMutableClock(DateTimeOffset.UtcNow), context, actor);
        return (db, audit, context, actor);
    }
}
