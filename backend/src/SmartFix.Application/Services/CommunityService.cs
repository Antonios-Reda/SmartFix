using Microsoft.EntityFrameworkCore;
using SmartFix.Application.Common.Interfaces;
using SmartFix.Application.Common.Models;
using SmartFix.Application.DTOs;
using SmartFix.Domain.Entities;
using SmartFix.Domain.Enums;
using SmartFix.Domain.Exceptions;

namespace SmartFix.Application.Services;

public class CommunityService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IAuditLogger _audit;

    public CommunityService(IAppDbContext db, ICurrentUser user, IAuditLogger audit)
    {
        _db = db;
        _user = user;
        _audit = audit;
    }

    private bool IsAdmin => _user.Role == UserRole.Admin;

    public async Task<PagedResult<CommunityPostDto>> ListPostsAsync(string? search, string? tag, bool includeHidden, int page, int pageSize, CancellationToken ct = default)
    {
        var q = _db.CommunityPosts.AsNoTracking().Include(p => p.Technician).AsQueryable();
        q = IsAdmin && includeHidden ? q.Where(p => p.Status != ContentStatus.Deleted) : q.Where(p => p.Status == ContentStatus.Visible);
        if (!string.IsNullOrWhiteSpace(search)) { var s = search.Trim(); q = q.Where(p => p.Title.Contains(s) || p.Content.Contains(s)); }
        if (!string.IsNullOrWhiteSpace(tag)) { var t = tag.Trim().ToLowerInvariant(); q = q.Where(p => ("," + p.Tags + ",").Contains("," + t + ",")); }
        var paged = await q.OrderByDescending(p => p.CreatedAt).ToPagedResultAsync(page, pageSize, ct);
        var ids = paged.Items.Select(p => p.Id).ToList();
        var counts = await _db.CommunityComments.Where(c => ids.Contains(c.PostId) && c.Status == ContentStatus.Visible).GroupBy(c => c.PostId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        return new PagedResult<CommunityPostDto>(paged.Items.Select(p => p.ToDto(counts.GetValueOrDefault(p.Id))).ToList(), paged.Page, paged.PageSize, paged.TotalCount);
    }

    public async Task<CommunityPostDetailDto> GetPostAsync(int id, CancellationToken ct = default)
    {
        var p = await _db.CommunityPosts.AsNoTracking().Include(x => x.Technician).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Post", id);
        if (p.Status != ContentStatus.Visible && !IsAdmin) throw new NotFoundException("Post", id);
        var commentsQ = _db.CommunityComments.AsNoTracking().Include(c => c.Technician).Where(c => c.PostId == id);
        commentsQ = IsAdmin ? commentsQ.Where(c => c.Status != ContentStatus.Deleted) : commentsQ.Where(c => c.Status == ContentStatus.Visible);
        var comments = await commentsQ.OrderBy(c => c.CreatedAt).ToListAsync(ct);
        return new CommunityPostDetailDto(p.ToDto(comments.Count(c => c.Status == ContentStatus.Visible)), comments.Select(c => c.ToDto()).ToList());
    }

    public async Task<CommunityPostDto> CreatePostAsync(CreatePostRequest r, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Technician) throw new ForbiddenException();
        var tags = (r.Tags ?? Array.Empty<string>()).Select(t => t.Trim().ToLowerInvariant().Replace(",", "")).Where(t => t.Length is > 0 and <= 30).Distinct().Take(5);
        var p = new CommunityPost { TechnicianId = _user.Id, Title = r.Title.Trim(), Content = r.Content.Trim(), Tags = string.Join(",", tags) };
        _db.CommunityPosts.Add(p);
        await _db.SaveChangesAsync(ct);
        p.Technician = await _db.Technicians.AsNoTracking().FirstAsync(t => t.Id == _user.Id, ct);
        return p.ToDto(0);
    }

    public async Task<CommunityCommentDto> AddCommentAsync(int postId, CreateCommentRequest r, CancellationToken ct = default)
    {
        if (_user.Role != UserRole.Technician) throw new ForbiddenException();
        var post = await _db.CommunityPosts.FirstOrDefaultAsync(p => p.Id == postId && p.Status == ContentStatus.Visible, ct) ?? throw new NotFoundException("Post", postId);
        var c = new CommunityComment { PostId = post.Id, TechnicianId = _user.Id, Content = r.Content.Trim() };
        _db.CommunityComments.Add(c);
        await _db.SaveChangesAsync(ct);
        c.Technician = await _db.Technicians.AsNoTracking().FirstAsync(t => t.Id == _user.Id, ct);
        return c.ToDto();
    }

    public async Task ModeratePostAsync(int id, ContentStatus status, string reason, CancellationToken ct = default)
    {
        if (!IsAdmin) throw new ForbiddenException();
        if (!Enum.IsDefined(status)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "status must be Visible, Hidden or Deleted.");
        if (status == ContentStatus.Visible && string.IsNullOrWhiteSpace(reason)) reason = "restored";
        if (status != ContentStatus.Visible && string.IsNullOrWhiteSpace(reason)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "A reason is required.");
        var p = await _db.CommunityPosts.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Post", id);
        p.Status = status;
        p.ModeratedByAdminId = _user.Id;
        p.ModerationReason = reason.Trim();
        p.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync($"community.post.{status.ToString().ToLowerInvariant()}", "CommunityPost", p.Id, new { reason = p.ModerationReason }, ct);
    }

    public async Task ModerateCommentAsync(int id, ContentStatus status, string reason, CancellationToken ct = default)
    {
        if (!IsAdmin) throw new ForbiddenException();
        if (!Enum.IsDefined(status)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "status must be Visible, Hidden or Deleted.");
        if (status != ContentStatus.Visible && string.IsNullOrWhiteSpace(reason)) throw new BusinessRuleException(ErrorCodes.ValidationFailed, "A reason is required.");
        var c = await _db.CommunityComments.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Comment", id);
        c.Status = status;
        c.ModeratedByAdminId = _user.Id;
        c.ModerationReason = string.IsNullOrWhiteSpace(reason) ? "restored" : reason.Trim();
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync($"community.comment.{status.ToString().ToLowerInvariant()}", "CommunityComment", c.Id, new { reason = c.ModerationReason }, ct);
    }
}
