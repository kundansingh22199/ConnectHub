# KChat Web Push setup

KChat uses SignalR for live updates while a page is open and Web Push for browser/OS notifications when the page is in the background.

## 1. Restore packages

Restore NuGet packages after pulling the branch. The Web project now references the `WebPush` package.

## 2. Generate VAPID keys

Generate one VAPID key pair in a temporary .NET console app that references the `WebPush` NuGet package:

```csharp
using WebPush;

var keys = VapidHelper.GenerateVapidKeys();
Console.WriteLine("Public: " + keys.PublicKey);
Console.WriteLine("Private: " + keys.PrivateKey);
```

Keep the private key secret. Do not commit either key to Git.

## 3. Configure hosting environment variables

Set these application environment variables in the hosting control panel:

- `Vapid__PublicKey` = generated public key
- `Vapid__PrivateKey` = generated private key
- `Vapid__Subject` = `https://connecthub-kundan.runasp.net`

Use the same key pair for every deployment. If the keys change, existing device subscriptions must be renewed.

## 4. Create the subscriptions table

In Visual Studio Package Manager Console, select `ConnectHub.Infrastructure` as the Default project and run:

```powershell
Add-Migration AddDevicePushSubscriptions -Project ConnectHub.Infrastructure -StartupProject ConnectHub.Web
Update-Database -Project ConnectHub.Infrastructure -StartupProject ConnectHub.Web
```

Review the generated migration before applying it to the live database. The migration creates `DevicePushSubscriptions`, with one unique hashed endpoint per browser/device.

## 5. Enable notifications on each device

Deploy the application over HTTPS. Sign in separately on each Android, Windows, or supported macOS browser and click **Enable sound & notifications** once. Allow browser notifications when prompted. Each browser profile/device stores its own subscription.

If the browser permission was previously denied, change it in that browser's site settings and reload KChat.

## Notes

- Android Chrome and Windows Chrome/Edge support Web Push. macOS support depends on the browser and OS version; Safari Web Push has additional web-app/permission requirements.
- Browser and OS notification settings, Focus/Do Not Disturb, battery restrictions, and connectivity can delay or suppress alerts.
- SignalR live updates require an active connection. Web Push can notify in the background after permission and subscription are configured.
- Notification clicks focus an existing KChat tab and request that it opens the target chat through the existing POST flow. If no KChat tab is open, the notification opens the Chat List.
