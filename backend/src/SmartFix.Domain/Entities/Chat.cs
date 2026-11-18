using SmartFix.Domain.Common;
using SmartFix.Domain.Enums;

namespace SmartFix.Domain.Entities;

public class ChatSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public UserRole OwnerRole { get; set; }
    public int OwnerId { get; set; }
    /// <summary>"ar" or "en". Null until the user picks a language.</summary>
    public string? Language { get; set; }
    public int MessageCount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;
    public ICollection<ChatMessage> Messages { get; set; } = new List<ChatMessage>();
}

public class ChatMessage : BaseEntity
{
    public Guid SessionId { get; set; }
    public ChatRole Role { get; set; }
    public string Content { get; set; } = string.Empty;
    /// <summary>Optional structured payload (e.g. classification JSON) attached to an assistant reply.</summary>
    public string? StructuredJson { get; set; }
    public ChatSession Session { get; set; } = null!;
}
