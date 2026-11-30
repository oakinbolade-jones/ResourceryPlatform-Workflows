using System;
using System.IO;
using System.Linq;
using System.Reflection;
using OpenIddict.Server;

foreach (var packageName in new[] { "volo.abp.account.web", "volo.abp.account.web.openiddict" })
{
    var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages", packageName);
    if (!Directory.Exists(root)) continue;

    foreach (var dll in Directory.EnumerateFiles(root, "*.dll", SearchOption.AllDirectories))
    {
        try
        {
            var assembly = Assembly.LoadFrom(dll);
            foreach (var type in assembly.GetTypes())
            {
                if (type.FullName?.EndsWith(".LoginModel") == true || type.FullName?.EndsWith(".RegisterModel") == true || type.FullName?.EndsWith(".ForgotPasswordModel") == true)
                {
                    Console.WriteLine(type.FullName);
                    foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                        Console.WriteLine("  " + method);
                }
            }
        }
        catch (ReflectionTypeLoadException ex)
        {
            foreach (var type in ex.Types.Where(t => t != null && (t.FullName?.EndsWith(".LoginModel") == true || t.FullName?.EndsWith(".RegisterModel") == true || t.FullName?.EndsWith(".ForgotPasswordModel") == true)))
            {
                Console.WriteLine(type!.FullName);
                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                    Console.WriteLine("  " + method);
            }
        }
    }
}

foreach (var type in typeof(OpenIddictServerEvents).Assembly.GetTypes())
{
    if (type.FullName?.Contains("OpenIddictServerEvents") == true || type.Name.Contains("ProcessSignIn") || type.Name.Contains("GenerateToken"))
    {
        Console.WriteLine(type.FullName);
        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            Console.WriteLine("  " + method);
    }
}

var packageRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
foreach (var assemblyPath in Directory.EnumerateFiles(packageRoot, "*.dll", SearchOption.AllDirectories))
{
    try
    {
        var assembly = Assembly.LoadFrom(assemblyPath);
        foreach (var type in assembly.GetTypes())
        {
            if (type.FullName == "Volo.Abp.Account.Web.Pages.Account.LoginModel"
                || type.FullName == "Volo.Abp.Account.Web.Pages.Account.RegisterModel"
                || type.FullName == "Volo.Abp.Account.Web.Pages.Account.ForgotPasswordModel"
                || type.FullName == "Volo.Abp.Account.Web.Pages.Account.OpenIddictSupportedLoginModel")
            {
                Console.WriteLine(type.FullName);
                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                    Console.WriteLine("  " + method);
            }
        }
    }
    catch { }
}

foreach (var assemblyPath in Directory.EnumerateFiles(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Volo.Abp.Account*.dll", SearchOption.AllDirectories))
{
    try
    {
        var assembly = Assembly.LoadFrom(assemblyPath);
        foreach (var type in assembly.GetTypes())
        {
            if (type.FullName == "Volo.Abp.Account.Web.Pages.Account.LoginModel"
                || type.FullName == "Volo.Abp.Account.Web.Pages.Account.RegisterModel"
                || type.FullName == "Volo.Abp.Account.Web.Pages.Account.ForgotPasswordModel")
            {
                Console.WriteLine(type.FullName);
                foreach (var constructor in type.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
                    Console.WriteLine("  ctor " + constructor);
            }
        }
    }
    catch { }
}
