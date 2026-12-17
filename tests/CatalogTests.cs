using System.Text.Json;

public class CatalogTests
{
    [Fact]
    public void LoadsVariantsAndRejectsUnsafeProperties()
    {
        var items=Planner.Roles.Distinct().Select((role,i)=>new Template("scene"+i,role,1,2,35)).ToList();
        Template[] Load() => Planner.Catalog(JsonSerializer.Serialize(items,JsonSerializerOptions.Web));
        Assert.Equal(5,Load().Length);
        items.Add(new Template("placar-gold","placar",1,2,35,"#FFDA49","zoom","Final"));
        Assert.Equal(6,Load().Length);
        items[^1]=items[^1] with { Animation="javascript" };
        Assert.Throws<InvalidDataException>(()=>Load());
        items[^1]=items[^1] with { Animation="slide",Accent="url(example)" };
        Assert.Throws<InvalidDataException>(()=>Load());
    }
}
