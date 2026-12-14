self.addEventListener("push", event => {
    let payload = {};
    try {
        payload = event.data ? event.data.json() : {};
    } catch {
        payload = { body: event.data ? event.data.text() : "You have a new message." };
    }

    const title = payload.title || "KChat";
    const options = {
        body: payload.body || "You have a new message.",
        tag: "kchat-message-" + (payload.conversationId || "general"),
        renotify: true,
        data: { conversationId: Number(payload.conversationId) || 0 }
    };

    event.waitUntil(self.registration.showNotification(title, options));
});

self.addEventListener("notificationclick", event => {
    event.notification.close();
    const conversationId = Number(event.notification.data?.conversationId) || 0;

    event.waitUntil((async () => {
        const windows = await clients.matchAll({ type: "window", includeUncontrolled: true });
        for (const client of windows) {
            if ("focus" in client) {
                await client.focus();
                client.postMessage({ type: "KCHAT_OPEN_CONVERSATION", conversationId });
                return;
            }
        }
        await clients.openWindow("/Chat");
    })());
});
