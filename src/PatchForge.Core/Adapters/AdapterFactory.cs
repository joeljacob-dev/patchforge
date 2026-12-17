using PatchForge.Core.Adapters;
using PatchForge.Core.Models;

namespace PatchForge.Core.Adapters;

public class AdapterFactory
{
    private readonly Dictionary<PatchCategory, IPatchAdapter> _adapters = new();

    public AdapterFactory()
    {
        RegisterAdapter(new CustomizationAdapter());
        RegisterAdapter(new FunctionalityAdapter());
        RegisterAdapter(new BinaryAdapter());
    }

    public void RegisterAdapter(IPatchAdapter adapter)
    {
        _adapters[adapter.Category] = adapter;
    }

    public IPatchAdapter? GetAdapter(PatchCategory category)
    {
        return _adapters.TryGetValue(category, out var adapter) ? adapter : null;
    }

    public IPatchAdapter? GetAdapterById(string adapterId)
    {
        return _adapters.Values.FirstOrDefault(a => a.AdapterId == adapterId);
    }

    public IEnumerable<IPatchAdapter> GetAllAdapters() => _adapters.Values;
}