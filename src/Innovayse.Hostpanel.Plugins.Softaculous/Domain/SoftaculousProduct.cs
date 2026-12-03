namespace Innovayse.Hostpanel.Plugins.Softaculous.Domain;

/// <summary>
/// A Softaculous licence the plugin sells: the product id the host stores and the server type the NOC API is sent.
/// </summary>
/// <param name="Id">The product id. Not empty.</param>
/// <param name="Name">The display name. Not empty.</param>
/// <param name="ServerType">The value of the <c>servertype</c> argument of a purchase.</param>
public sealed record SoftaculousProduct(string Id, string Name, string ServerType);
