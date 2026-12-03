# Hostpanel Softaculous plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A licence plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that sells Softaculous licences through a
Softaculous NOC reseller account. It is owned and published by Innovayse. It is an external plugin: a separate .NET class
library that references only the published `Hostpanel.Sdk` package and implements `ILicenceProviderPlugin`.

- Plugin id: `softaculous`, type `Provisioning`, capability `licence`, server module `softaculous`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0**, pinned in `Directory.Packages.props`, the first SDK release that contains
  `ILicenceProviderPlugin`; it first ships with host 0.12.0 (`minHostVersion`).
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).
- **Not tested against a real NOC account, and the reply shape of the NOC API is not publicly documented.** Read
  [docs/operator.md](docs/operator.md) before using it.

## What it does

One plugin instance serves every NOC account. The host sends the server record with each call and the plugin keeps no
state. The provisioning reference of a licence is its NOC licence id (`lid`). The products are fixed, because the NOC API
has no product listing: `dedicated` (`servertype=1`) and `vps` (`servertype=2`), each bound to an IP address only.

Every call is a POST to `https://www.softaculous.com/clients?ca=<action>` with a form body that carries `nocname`,
`nocpass`, `json=1` and the action's fields, as the [NOC API page](https://www.softaculous.com/docs/admin/noc-api/)
documents them.

| Host operation | NOC action (`ca=`) and fields | Notes |
|---|---|---|
| List products | none | `dedicated` and `vps`, `Bindings` = `IpAddress`. |
| Issue | `softaculous` (`ips=`), then `softaculous_buy` (`purchase=1`, `ips`, `toadd=1M`, `servertype`, `autorenew=1`, `notes`) | Looks at the address first; see Idempotency. The result is read back from the address. |
| Read | `softaculous` (`start`, `len`), paged until the `lid` is found | The NOC API cannot filter a listing by licence id. |
| Change the IP address | `softaculous_showlicense` (`editlicense=1`, `lid`, `ips[]`) | In place; the `lid` stays. The result is read back. |
| Cancel | `softaculous_cancel` (`cancel_license=1`, `licip`, `force=1`) | Cancels without a refund claim; the result is read back. |
| Suspend, unsuspend | none | `NotSupported`: the NOC API has no action that suspends a licence. Nothing is sent. |
| Test connection | `softaculous` (`start=0`, `len=1`) | Read only. |

All calls go through the host's `IPanelTransport`; the plugin never creates its own `HttpClient`.

### Credentials

The NOC user name and password, in the host's server form:

| Server field | Value |
|---|---|
| Host name | `www.softaculous.com` (no other host is accepted) |
| Port | empty or `443` |
| SSL | on |
| Username | the NOC user name |
| Password | the NOC password |

The host stores the password encrypted. The NOC API takes the credentials as form fields, so the plugin sends them only in
the body of a POST to `www.softaculous.com` on 443, never in an address, and never writes them to a log line, an exception
message or a result. The licence key is never read.

### Idempotency and failing safely

- An order first lists the licences of the address. A licence in force there that carries this service's reference in its
  `notes` (and the ordered server type) is the answer of an earlier attempt: `AlreadyApplied`, nothing is bought. Any
  other licence in force there refuses the order with `AddressTaken`.
- After a purchase, the plugin lists the address again and answers the licence it finds. A purchase the vendor accepted but
  does not list yet is thrown, so the host keeps the service pending; the retry finds the licence and buys nothing.
- A cancel of a licence that is cancelled, expired or not listed is `AlreadyApplied`.
- Anything whose outcome is unknown (unreachable vendor, timeout, HTTP 429 or 5xx, a body that is not a JSON object) is
  thrown as `SoftaculousApiException`; a licence is never reported issued unless the vendor lists it.
- The vendor's error text is never read, returned or logged; a vendor error is `Refused` with `Other`.

## Building and testing

See [rules/testing.md](rules/testing.md). The tests run against an in-process stub NOC server and include the SDK's
`LicenceContract` checks.

## Repository rules

See [rules/README.md](rules/README.md).
