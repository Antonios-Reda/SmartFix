using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;

namespace SmartFix.Infrastructure.Persistence.Configurations;

public class CommunityPostConfiguration : IEntityTypeConfiguration<CommunityPost>
{
    public void Configure(EntityTypeBuilder<CommunityPost> b)
    {
        b.ToTable("COMMUNITY_POSTS");
        b.Property(x => x.Title).HasMaxLength(150).IsRequired();
        b.Property(x => x.Content).HasMaxLength(5000).IsRequired();
        b.Property(x => x.Tags).HasMaxLength(200).IsRequired();
        b.Property(x => x.ModerationReason).HasMaxLength(500);
        b.EnumAsString(x => x.Status, "COMMUNITY_POSTS", "Status", 20);
        b.HasIndex(x => new { x.Status, x.CreatedAt });
        b.HasOne(x => x.Technician).WithMany().HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CommunityCommentConfiguration : IEntityTypeConfiguration<CommunityComment>
{
    public void Configure(EntityTypeBuilder<CommunityComment> b)
    {
        b.ToTable("COMMUNITY_COMMENTS");
        b.Property(x => x.Content).HasMaxLength(2000).IsRequired();
        b.Property(x => x.ModerationReason).HasMaxLength(500);
        b.EnumAsString(x => x.Status, "COMMUNITY_COMMENTS", "Status", 20);
        b.HasIndex(x => new { x.PostId, x.CreatedAt });
        b.HasOne(x => x.Post).WithMany(p => p.Comments).HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Technician).WithMany().HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ChatSessionConfiguration : IEntityTypeConfiguration<ChatSession>
{
    public void Configure(EntityTypeBuilder<ChatSession> b)
    {
        b.ToTable("CHAT_SESSIONS");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Language).HasMaxLength(2);
        b.EnumAsString(x => x.OwnerRole, "CHAT_SESSIONS", "OwnerRole", 20);
        b.HasIndex(x => new { x.OwnerRole, x.OwnerId });
        b.HasIndex(x => x.LastActivityAt);
    }
}

public class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(EntityTypeBuilder<ChatMessage> b)
    {
        b.ToTable("CHAT_MESSAGES");
        b.Property(x => x.Content).HasMaxLength(4000).IsRequired();
        b.EnumAsString(x => x.Role, "CHAT_MESSAGES", "Role", 20);
        b.HasIndex(x => new { x.SessionId, x.CreatedAt });
        b.HasOne(x => x.Session).WithMany(s => s.Messages).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
    }
}
