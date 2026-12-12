using System.Reflection;
using Xunit;

namespace Devlane.Api.Tests;

/// <summary>Keeps dependencies pointing inwards: Api -> Infrastructure -> Application -> Domain.</summary>
public class ArchitectureTests
{
    /// <summary>Lấy tên các assembly được tham chiếu, bỏ các assembly hệ thống.</summary>
    private static IEnumerable<string> References(string assembly) =>
        Assembly.Load(assembly).GetReferencedAssemblies().Select(a => a.Name!).Where(n => !n.StartsWith("System") && n != "netstandard");

    /// <summary>Kiểm tra tầng Domain không phụ thuộc tầng nào.</summary>
    [Fact]
    public void Domain_depends_on_nothing()
        => Assert.Empty(References("Devlane.Domain"));

    /// <summary>Kiểm tra tầng Application chỉ phụ thuộc Domain và các abstraction.</summary>
    [Fact]
    public void Application_depends_only_on_domain_and_framework_abstractions()
        => Assert.All(References("Devlane.Application"), name => Assert.True(
            name == "Devlane.Domain" || (name.StartsWith("Microsoft.Extensions.") && name.EndsWith(".Abstractions")),
            $"Devlane.Application must not reference {name}"));

    /// <summary>Kiểm tra tầng Infrastructure không phụ thuộc tầng Api.</summary>
    [Fact]
    public void Infrastructure_does_not_depend_on_the_api()
        => Assert.DoesNotContain("Devlane.Api", References("Devlane.Infrastructure"));
}
