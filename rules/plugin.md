# The plugin

> **Required:** every member documented, every block braced, every change tested.
> [documentation.md](documentation.md) · [code-style.md](code-style.md) · [testing.md](testing.md)

This repository holds one Hostpanel provisioning plugin for Softaculous licences (the Softaculous NOC reseller API), published by
Innovayse. The plugin contract is the `Hostpanel.Sdk` NuGet package, pinned to one released version in
`Directory.Packages.props`. Move the pin deliberately, with a `CHANGELOG.md` entry.

## Layout

```
src/Innovayse.Hostpanel.Plugins.Softaculous/
  plugin.json                  the manifest the host reads
  Domain/                      pure rules and value types: licences, products, notes, results
    Enums/                     the enums, with explicit values
    Exceptions/                the one exception for an answer that leaves the outcome unknown
  Application/                 the entry point (SoftaculousProvisioningProvider) and the behaviour it orchestrates
    Interfaces/                ports: the calls the plugin makes to the platform, as ISoftaculousApi
  Infrastructure/              everything that touches the outside world
    Configuration/             the endpoint and credentials, actions, field names, operation labels, limits
tests/Innovayse.Hostpanel.Plugins.Softaculous.Tests/   mirrors src/, plus Architecture/ and Support/
docs/operator.md               what an operator needs to run the plugin, and what has not been verified
```

Dependencies point inward only: Infrastructure may use Application and Domain, Application may use Domain, Domain uses
nothing of ours. The entry point is the one Application class allowed to build the Infrastructure client, because the host
creates the plugin and the plugin has to compose itself. `Architecture/LayerDependencyTests` enforces this.

## The manifest (`plugin.json`)

- `id` is the plugin id: lower case, digits and single hyphens, never changed after release.
- `author` is `Innovayse`. `type` is `Provisioning`. `capabilities` lists `licence`, the interface
  (`ILicenceProviderPlugin`) the provider implements; a capability is declared only when it is implemented. `serverModules`
  lists the module ids the plugin serves. There is no `serverAccountIdLabel`: the NOC API has no
  sub-account or group the plugin could use.
- `minHostVersion` is the first host that knows the licence contract of the SDK. It is 0.12.0 (SDK 3.19.0 / host 0.12.0).
- `entryPoint` is the full name of the provider class and must be updated if the class moves.
- `version` equals `<Version>` in the project file and the release tag, without the `v`.

## What a plugin may and may not do

- **Never carry the host's assemblies.** The SDK is referenced with `ExcludeAssets="runtime"`: the host already loads it.
- **Reach the platform only through `IPanelTransport`.** The plugin never creates its own `HttpClient`.
- **The credentials go only to the API's own host and port**, `www.softaculous.com` on 443, over SSL, in the form body of
  a POST (the NOC API takes `nocname` and `nocpass` as form fields; it has no header authentication). They are never put
  in an address. A server record that names another host or port, or is saved without SSL, gets no endpoint. An answer
  that finally came from another address, and a redirect, are thrown.
- **A transport fault is wrapped, never passed on.** Infrastructure turns every transport fault into a
  `SoftaculousApiException` of kind `Unreachable` without the inner exception, because the message of a fault names the
  host and the port. Every unknown outcome is a `SoftaculousApiException` with a kind (`RateLimited`, `ServerError`,
  `Unreachable`, `TimedOut`, `Unexpected`).
- **Refusals, missing licences and unsupported operations are outcomes**, never exceptions. Throw only when the result is
  unknown (a rate limit, a server error, a platform that cannot be reached, an answer that is not the documented JSON), so
  the host keeps the service pending and retries.
- **An outcome is decided from the HTTP status and the structured members** (whether `error` is present, the licence
  list) only, never from the vendor's error text. The text is not even read, returned or logged.
- **A change is checked against the state.** The NOC API documentation shows no reply body for a purchase, an IP change
  or a cancel, so the plugin never reads one: after every change it lists the licences of the address and answers from
  what is there. The licence list is the one reply shape the plugin depends on (see `docs/operator.md`).
- **A licence is marked with the host's reference.** The reference is written as the licence's `notes` (at most 64
  characters, hashed when longer), which is how a retried order tells its own licence from somebody else's.
- **Every operation is idempotent**, as the SDK contract states. A cancel of an expired, cancelled or unknown licence is
  `AlreadyApplied`.
- **Never log or report a credential, and never put one in an address.**
- **No external product names beyond the vendor, internal system names or real server data** in code, comments, fixtures or
  documentation.

## Signing and release

An uploaded package carries a detached Ed25519 signature, `plugin.sig`, at its root, made by the release workflow in the
protected `release` environment. The private key never enters this repository.

1. Bump `<Version>` in the project file, `version` in `plugin.json`, and add a `CHANGELOG.md` section headed `## [X.Y.Z]`
   with at least 10 characters of notes.
2. Merge to `main`; `ci.yml` must be green.
3. Push the tag `vX.Y.Z`. `release.yml` verifies the versions, builds and tests, then stops at the `release` environment,
   signs the package and uploads it to the plugin marketplace.
