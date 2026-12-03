# Testing

> **Required:** every member documented (tests included), every block braced, every change tested.
> [documentation.md](documentation.md) · [code-style.md](code-style.md)

A change is finished when its tests exist and pass. Tests are written with the code, in the same change.

## The test project

`tests/Innovayse.Hostpanel.Plugins.Softaculous.Tests` mirrors `src/`: `Domain/`, `Application/`, `Infrastructure/`, plus
`Architecture/` and `Support/` (the stub server and sample payloads). xUnit.

| Folder | Tests | Against |
|---|---|---|
| `Domain/` | every rule and value type: notes, products | nothing, pure |
| `Application/` | the provider through its public surface: an order, a duplicate order, an address change, a cancel, a vendor error, an unknown licence, the connection test, no secret in a log, and the `LicenceContract` checks of the SDK | the stub NOC server behind a fake `IPanelTransport` |
| `Infrastructure/` | the endpoint (where the credentials may go, how they are sent) and the reading of the vendor's JSON | the same stub, and documented sample bodies |
| `Architecture/` | the layer rules as assertions | the compiled assembly |
| root | manifest and release metadata tests | the manifest copied beside the test assembly |

Test names are `Method_Scenario_Expectation`. Every test class and method carries an XML summary.

## Rules

- **No network, ever.** The platform is `StubSoftaculousServer`, an `HttpMessageHandler` that keeps the state of a few
  licences and records requests. The SDK offers no stub HTTP server for plugin tests; this one stands in its place. Its
  reply bodies are built in `Support/SoftaculousReplies`. The public NOC API documentation shows no reply body, so their
  shape is the one described in `docs/operator.md` (to be confirmed against the NOC API SDK), synthetic values only.
- **No mocks of our own code.** Real classes run; only the outside (the HTTP handler, the transport, the clock) is replaced
  by a fake. A mocking library is not used.
- **Secrets never leak.** Tests assert that the password, the encoded credential, a sentence of the vendor and the host of
  a transport fault do not appear in a result, an exception message, an address, a body or a log line.
- **Fixtures are synthetic.** No real host name, address, key or licence.

## Running

Run the build and the tests with the repository's `.editorconfig` in the build; warnings are errors:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```
