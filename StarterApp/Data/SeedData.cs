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
                        }
                    );
                    isSeeding = true;
                }

                if (isSeeding)
                    context.SaveChanges();
            }
        }
    }
}
