namespace IEoRP.UI;

internal static class PantheonChecklistUI
{
    internal static bool Click(int item) => GetInstance<Core.IEoRP>().Call("OpenRecipe", item) is true;
}
