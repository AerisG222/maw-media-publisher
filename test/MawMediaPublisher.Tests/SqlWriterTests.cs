using MawMediaPublisher.Models;
using MawMediaPublisher.Sql;

namespace MawMediaPublisher.Tests;

public class SqlWriterTests
{
    // the sql is sometimes edited to add media to an existing category, which already has its teaser
    [Fact]
    public async Task GenerateSql_MakesTheFirstMediaTheTeaserOnlyWhenTheCategoryHasNone()
    {
        var dir = Directory.CreateTempSubdirectory("mmp-sql-");

        try
        {
            var category = new Category("Test", dir.FullName, new DateTime(2026, 7, 4), "admin", "/local", "/remote", "server", "user", "key")
            {
                Media = [
                    new MediaFile("a.jpg", MediaType.Image),
                    new MediaFile("b.jpg", MediaType.Image),
                    new MediaFile("c.jpg", MediaType.Image)
                ]
            };

            await new SqlWriter().GenerateSql(category);

            var teasers = (await File.ReadAllTextAsync(category.SqlFile, TestContext.Current.CancellationToken))
                .Split("INSERT INTO media.category_media")
                .Skip(1)
                // the values: category id, media id, slug, is_teaser
                .Select(x => x.Split("VALUES (")[1].Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[3])
                .ToArray();

            Assert.Equal(
                [
                    $"NOT EXISTS (SELECT 1 FROM media.category_media WHERE category_id = '{category.Id}' AND is_teaser),",
                    "false,",
                    "false,"
                ],
                teasers
            );
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }
}
