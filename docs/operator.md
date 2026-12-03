# Operator guide: Softaculous plugin

> **This plugin has NOT been tested against a real Softaculous NOC account.** Its tests run against an in-process stub.
> The public NOC API documentation describes the requests but shows **no reply body**, so the reply shape the plugin reads
> is an assumption listed at the end of this page. Confirm it with the NOC API SDK (NOC panel, *Download API*) and the
> API's sandbox mode before you sell with the plugin.

## What you need

- A Softaculous NOC reseller account, with a user name and a password.
- In Hostpanel, a server of this plugin (module `softaculous`) with:
  - host name `www.softaculous.com` (no other host is accepted), port empty or 443, SSL on;
  - **Username** and **Password**: the NOC user name and password (`nocname`, `nocpass`). The host stores the password
    encrypted; the plugin sends it only in the form body of a POST to `www.softaculous.com`, and it is never logged.
- A Hostpanel product per licence kind: product id `dedicated` (server type 1) or `vps` (server type 2).

## Behaviour to know

- A licence is for **one IP address**. The NOC API binds licences to an IP address only (`ips`); a client who enters a host
  name or a domain is refused with an invalid address message.
- Ordering for an address that already holds a licence in force of another service is refused as *address taken*. A
  repeated order for the same service finds its licence and buys nothing.
- A licence is bought for **one month with the vendor's auto renewal on** (`toadd=1M`, `autorenew=1`). The vendor renews
  and charges the NOC balance monthly until the licence is cancelled; Hostpanel's own billing period for the client is
  independent of that.
- **Changing the IP address** moves the licence in place (`softaculous_showlicense` with `editlicense=1`); the licence id
  stays. The NOC panel may limit how often an IP can be changed; such a refusal is shown as a generic refusal.
- **Cancel** uses `softaculous_cancel` with `force=1`, which the documentation describes as cancelling without claiming a
  refund. A refund, when the vendor allows one, is claimed by the operator in the NOC panel (licence logs, then refund)
  before the service is terminated. The plugin never claims a refund by itself.
- **Suspend and unsuspend are not available.** The NOC API has no action that suspends a licence. A suspended Hostpanel
  service keeps its licence active; terminate the service to cancel the licence.
- A licence reads as *Expired* once its `expires` date is past, *Active* when the vendor reports it active, and *Cancelled*
  otherwise. The NOC API has no pending or suspended state.
- The plugin never reads or shows the licence key: Softaculous checks a licence by the server's IP address.

## Vendor limits

| Topic | What the NOC API documentation says |
|---|---|
| Binding | IP address only (`ips`, `ips[]`, `licip`). No host name or domain binding. |
| Suspend | No action. |
| Renewal | `softaculous_buy` is "purchase/renew"; auto renewal is set per licence (`autorenew`, or `softaculous_renewals` with `addrenewal` / `cancelrenewal`). |
| Cancel and refund | `softaculous_cancel` (`lickey` or `licip`); "If the license expires after more than one month you will receive an error to claim a refund first", unless `force=1`. Refund: `softaculous_refund` with an `actid` from `softaculous_licenselogs`. No refund window is stated on the page. |
| Authentication | `nocname` and `nocpass` form fields. The sandbox section also mentions an "apikey/apipass", without field names; it is not used. |
| Reply format | `json=1`. No reply body is shown on the page. |

## Assumptions to confirm before release

1. **Reply shape.** A call that was not carried out has a non-empty `error` member (array, object or string). A listing
   (`ca=softaculous`) has a `licenses` object keyed by licence id (an array is also accepted), and each licence has `lid`,
   `ip` (array or string), `type` (`1` or `2`), `active` (`1` when active), `expires` (`YYYYMMDD`) and `notes`. The plugin
   reads nothing else; every change is checked by listing again.
2. **Notes are listed.** Idempotency uses the `notes` stored at purchase. When the listing does not return `notes`, the
   plugin falls back to matching the server type, which still never buys twice for one address.
3. **`start` is a 0-based offset** ("pass 99 to start at the 100th licence") and `len` is honoured. A lookup by licence id
   reads at most 500 pages of 100 licences.
4. **Wrong credentials** are answered with an `error` body (or HTTP 401/403) on a listing; the connection test reports them
   as an authentication failure.
5. **A cancelled licence** either disappears from the listing or is listed with `active` not `1`.
6. **The authorised e-mail field** of a purchase is not sent: its name is obfuscated on the public page. If the vendor
   requires it, add it from the SDK.

## Tested against a real reseller account?

**No.** Every test runs against `StubSoftaculousServer`, whose bodies follow the assumptions above.
