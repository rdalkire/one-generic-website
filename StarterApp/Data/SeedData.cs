using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using LibForBlog.BlogModels;
using System;
using System.Linq;

namespace StarterApp.Data
{
    public static class SeedData
    {
        public static void Initialize(IServiceProvider serviceProvider)
        {
            using (var context = new SomeDbContext(
                serviceProvider.GetRequiredService<
                    DbContextOptions<SomeDbContext>>()))
            {
                var isSeeding = false;

                if (!context.HomeText.Any())
                {
                    context.HomeText.AddRange(
                        new HomeText
                        {
                            Name = HomeTextNames.SiteName,
                            Value = "(site name)"
                        },
                        new HomeText
                        {
                            Name = HomeTextNames.IndexBody,
                            Value = "(home index body)"
                        },
                        new HomeText
                        {
                            Name = HomeTextNames.PrivacyBody,
                            Value = "(privacy policy text)"
                        },
                        new HomeText
                        {
                            Name = HomeTextNames.SiteIcon,
                            Value = string.Empty
                        }
                    );
                    isSeeding = true;
                }
                else if (!context.HomeText.Any(item =>
                    item.Name == HomeTextNames.SiteIcon))
                {
                    context.HomeText.Add(new HomeText
                    {
                        Name = HomeTextNames.SiteIcon,
                        Value = string.Empty
                    });
                    isSeeding = true;
                }

                if (isSeeding)
                    context.SaveChanges();
            }
        }
    }
}
