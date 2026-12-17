using System.Reflection;

var asm = Assembly.LoadFile(@"C:\Users\sentinel\.nuget\packages\deltasharp\1.1.0\lib\net10.0\DeltaSharp.dll");
try
{
    foreach (var type in asm.GetTypes())
    {
        Console.WriteLine($"TYPE: {type.FullName}");
        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
        {
            if (!method.IsSpecialName)
                Console.WriteLine($"  {method.ReturnType.Name} {method.Name}({string.Join(", ", method.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name))})");
        }
    }
}
catch (ReflectionTypeLoadException ex)
{
    foreach (var type in ex.Types.Where(t => t != null))
    {
        Console.WriteLine($"TYPE: {type.FullName}");
        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
        {
            if (!method.IsSpecialName)
                Console.WriteLine($"  {method.ReturnType.Name} {method.Name}({string.Join(", ", method.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name))})");
        }
    }
    foreach (var loaderEx in ex.LoaderExceptions.Where(e => e != null))
    {
        Console.WriteLine($"LOADER ERROR: {loaderEx.Message}");
    }
}
