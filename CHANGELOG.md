# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.1] - 2026-12-04

### Added

- The listing icon: the official Softaculous logo from the vendor's website, shipped as `assets/icon.png` and named
  by `icon` in `plugin.json`, so the marketplace and the admin show it instead of the colour block.

## [1.0.0]

First version of the Softaculous licence plugin (issue innovayse/hostpanel#1124).

Built on `Hostpanel.Sdk` 3.19.0 (SDK 3.19.0 / host 0.12.0), the first release with the licence contract
it implements (`ILicenceProviderPlugin`, `LicenceBinding`, `LicenceContract` and `PanelRefusalReason.AddressInvalid` and
`AddressTaken`). `minHostVersion` is 0.12.0.

### Added

- The `licence` capability for Softaculous through the NOC reseller API, authenticated with the NOC user name and password
  (`nocname`, `nocpass`, sent in the form body only): list products (`dedicated` and `vps`, IP address bindings only),
  order a licence for an IP address (one month, auto renewal on), read a licence, change its IP address in place, cancel it
  without a refund claim, and test the connection.
- The host's reference is stored as the `notes` of the licence, so a repeated order finds its licence and answers
  `AlreadyApplied`; a licence in force of another service on the address is refused with `AddressTaken`.
- Only a licence whose notes carry this host's own reference counts as ours. A licence in force on the address with no
  notes (or empty notes) may belong to another customer of the same reseller account, so it is refused with
  `AddressTaken` and never answered `AlreadyApplied`.
- A host name is refused with `AddressInvalid`: Softaculous licences are bound to an IP address.
- Suspend and unsuspend answer `NotSupported`: the NOC API has no such action.
- An operator page, `docs/operator.md`, that states the plugin was not tested against a real NOC account and lists the
  reply shape that has to be confirmed against the NOC API SDK.
