namespace Innovayse.Hostpanel.Plugins.Softaculous.Domain;

/// <summary>
/// The Softaculous licences the plugin sells. The NOC API has no product listing: a purchase names a server type, which
/// the documentation defines as <c>1</c> for a dedicated server and <c>2</c> for a VPS, so the products are fixed here.
/// </summary>
public static class SoftaculousProducts
{
    /// <summary>
    /// The licence for a dedicated server.
    /// </summary>
    public static readonly SoftaculousProduct Dedicated = new("dedicated", "Softaculous (dedicated server)", "1");

    /// <summary>
    /// The licence for a VPS.
    /// </summary>
    public static readonly SoftaculousProduct Vps = new("vps", "Softaculous (VPS)", "2");

    /// <summary>
    /// Gets every product, each once.
    /// </summary>
    public static IReadOnlyList<SoftaculousProduct> All { get; } = [Dedicated, Vps];

    /// <summary>
    /// Finds a product by its id, ignoring case.
    /// </summary>
    /// <param name="productId">The product id the host stored.</param>
    /// <returns>The product, or <see langword="null"/> when the id is not one of the plugin's.</returns>
    public static SoftaculousProduct? ById(string? productId)
    {
        var id = productId?.Trim();
        return All.FirstOrDefault(product => string.Equals(product.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Finds a product by the server type of a licence.
    /// </summary>
    /// <param name="serverType">The server type the NOC API reported.</param>
    /// <returns>The product, or <see langword="null"/> when the type is not one of the documented ones.</returns>
    public static SoftaculousProduct? ByServerType(string? serverType)
    {
        var type = serverType?.Trim();
        return All.FirstOrDefault(product => string.Equals(product.ServerType, type, StringComparison.Ordinal));
    }
}
