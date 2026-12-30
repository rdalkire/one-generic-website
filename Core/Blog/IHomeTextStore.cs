namespace Core.Blog;

public interface IHomeTextStore
{
    IReadOnlyList<HomeTextRecord> List();
    HomeTextRecord? Read(HomeTextName name);
    HomeTextRecord? Read(int id);
    HomeTextRecord Create(HomeTextName name, string value);
    HomeTextRecord Replace(HomeTextRecord record);
    bool Delete(int id);
}
