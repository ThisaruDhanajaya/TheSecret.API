
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public class BrandStoryService : IBrandStoryService
{
    private readonly ApplicationDbContext _db;

    public BrandStoryService(ApplicationDbContext db)
    {
        _db = db;
    }

    public Task<List<BrandStory>> GetAllAsync(
        bool publicOnly, CancellationToken ct)
    {
        var query = _db.BrandStories
            .AsNoTracking()
            .AsSplitQuery()
            .Include(x => x.Slides)
            .AsQueryable();

        if (publicOnly)
            query = query.Where(x => x.IsActive);

        return query.OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);
    }

    public Task<BrandStory?> GetByIdAsync(
        int id, bool publicOnly, CancellationToken ct)
    {
        var query = _db.BrandStories.AsNoTracking()
            .Include(x => x.Slides)
            .Where(x => x.Id == id);

        if (publicOnly)
            query = query.Where(x => x.IsActive);

        return query.FirstOrDefaultAsync(ct);
    }

    public async Task<BrandStory> CreateAsync(
        BrandStoryRequest r, CancellationToken ct)
    {
        var story = new BrandStory
        {
            BrandId = r.BrandId,
            Title = r.Title,
            Description = r.Description,
            IsActive = r.IsActive
        };

        _db.BrandStories.Add(story);
        await _db.SaveChangesAsync(ct);
        return story;
    }

    public async Task<bool> UpdateAsync(
        int id, BrandStoryRequest r, CancellationToken ct)
    {
        var story = await _db.BrandStories.FindAsync(
            new object[] { id }, ct);
        if (story == null) return false;

        story.BrandId = r.BrandId;
        story.Title = r.Title;
        story.Description = r.Description;
        story.IsActive = r.IsActive;

        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        var story = await _db.BrandStories.FindAsync(
            new object[] { id }, ct);
        if (story == null) return false;

        _db.BrandStories.Remove(story);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<BrandStorySlide?> AddSlideAsync(
        int storyId, BrandStorySlideRequest r, CancellationToken ct)
    {
        if (!await _db.BrandStories.AnyAsync(
            x => x.Id == storyId, ct))
            return null;

        var slide = new BrandStorySlide
        {
            BrandStoryId = storyId,
            ImageUrl = r.ImageUrl,
            Title = r.Title,
            Description = r.Description,
            LinkUrl = r.LinkUrl,
            SortOrder = r.SortOrder,
            IsActive = r.IsActive
        };

        _db.BrandStorySlides.Add(slide);
        await _db.SaveChangesAsync(ct);
        return slide;
    }

    public async Task<bool> UpdateSlideAsync(
        int slideId, BrandStorySlideRequest r, CancellationToken ct)
    {
        var slide = await _db.BrandStorySlides.FindAsync(
            new object[] { slideId }, ct);
        if (slide == null) return false;

        slide.ImageUrl = r.ImageUrl;
        slide.Title = r.Title;
        slide.Description = r.Description;
        slide.LinkUrl = r.LinkUrl;
        slide.SortOrder = r.SortOrder;
        slide.IsActive = r.IsActive;

        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteSlideAsync(
        int slideId, CancellationToken ct)
    {
        var slide = await _db.BrandStorySlides.FindAsync(
            new object[] { slideId }, ct);
        if (slide == null) return false;

        _db.BrandStorySlides.Remove(slide);
        await _db.SaveChangesAsync(ct);
        return true;
    }
}

