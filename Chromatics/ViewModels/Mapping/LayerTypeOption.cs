namespace Chromatics.ViewModels.Mapping
{
    /// <summary>Entry in the type list of a layer card, such as Static for a base layer.</summary>
    public sealed record LayerTypeOption(string Name, int Value, string Description)
    {
        public override string ToString() => Name;
    }
}
