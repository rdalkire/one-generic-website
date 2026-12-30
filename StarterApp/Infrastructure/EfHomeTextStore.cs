using Core.Blog;
using LibForBlog.BlogModels;
using Microsoft.EntityFrameworkCore;
using StarterApp.Data;

namespace StarterApp.Infrastructure;

public sealed class EfHomeTextStore(SomeDbContext context) : IHomeTextStore
{
    public IReadOnlyList<HomeTextRecord> List() =>
        context.HomeText
            .AsNoTracking()
            .OrderBy(record => record.Id)
            .Select(record => Map(record))
            .ToList();

    public HomeTextRecord? Read(HomeTextName name) =>
        context.HomeText
            .AsNoTracking()
            .Where(record => record.Name == (HomeTextNames)name)
            .Select(record => Map(record))
            .FirstOrDefault();

    public HomeTextRecord? Read(int id) =>
        context.HomeText
            .AsNoTracking()
            .Where(record => record.Id == id)
            .Select(record => Map(record))
            .FirstOrDefault();

    public HomeTextRecord Create(HomeTextName name, string value)
    {
        var entity = new HomeText
        {
            Name = (HomeTextNames)name,
            Value = value
        };
        context.HomeText.Add(entity);
        context.SaveChanges();
        return Map(entity);
    }

    public HomeTextRecord Replace(HomeTextRecord record)
    {
        var entity = context.HomeText
            .Single(item => item.Id == record.Id);
        entity.Name = (HomeTextNames)record.Name;
        entity.Value = record.Value;
        context.SaveChanges();
        return Map(entity);
    }

    public bool Delete(int id)
    {
        var entity = context.HomeText.Find(id);
        if (entity is null)
            return false;
        context.HomeText.Remove(entity);
        context.SaveChanges();
        return true;
    }

    private static HomeTextRecord Map(HomeText record) =>
        new(record.Id, (HomeTextName)record.Name, record.Value ?? string.Empty);
}
