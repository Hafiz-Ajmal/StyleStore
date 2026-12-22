"use strict";

(() => {
    const bell = document.getElementById("notificationBell");
    const badge = document.getElementById("notificationBadge");
    const panel = document.getElementById("notificationPanel");
    const list = document.getElementById("notificationList");
    const clearButton = document.getElementById("clearNotifications");
    const connectionStatus = document.getElementById("notificationConnectionStatus");
    if (!bell || !badge || !panel || !list || !clearButton) return;

    let unreadCount = 0;
    const seenOrders = new Set();
    const liveNotifications = new Map();
    const token = document.querySelector('#adminAntiforgery input[name="__RequestVerificationToken"]')?.value;

    function updateBadge() {
        badge.textContent = String(unreadCount);
        badge.hidden = unreadCount < 1;
    }

    function setConnectionStatus(message, state) {
        if (!connectionStatus) return;
        connectionStatus.textContent = message;
        connectionStatus.dataset.state = state;
    }

    function render(items) {
        seenOrders.clear();
        list.replaceChildren();
        if (!items.length) {
            const empty = document.createElement("li");
            empty.className = "notification-empty";
            empty.textContent = "No notifications yet.";
            list.append(empty);
            return;
        }
        for (const notification of items) {
            if (notification.orderId != null) seenOrders.add(String(notification.orderId));
            const item = document.createElement("li");
            item.className = `admin-notification-item${notification.isRead ? " is-read" : " is-unread"}`;
            const link = document.createElement("a");
            link.href = notification.url || `/Admin/Orders/Details/${notification.orderId}`;
            if (notification.id != null) link.dataset.notificationId = notification.id;
            const title = document.createElement("strong");
            title.textContent = notification.title || "New order";
            const message = document.createElement("span");
            message.textContent = notification.message || "An order was placed.";
            const time = document.createElement("small");
            time.textContent = new Date(notification.createdAtUtc).toLocaleString();
            link.append(title, message, time);
            item.append(link);
            list.append(item);
        }
    }

    async function loadNotifications() {
        try {
            const response = await fetch("/Admin/Notifications/Recent", { credentials: "same-origin" });
            if (!response.ok) throw new Error("Could not load notifications.");
            const data = await response.json();
            unreadCount = data.unreadCount || 0;
            const persisted = data.items || [];
            const byOrder = new Map(persisted.filter(item => item.orderId != null).map(item => [String(item.orderId), item]));
            const persistedOrders = new Set(byOrder.keys());
            for (const [orderId, item] of liveNotifications) byOrder.set(orderId, item);
            const merged = [...byOrder.values()].sort((left, right) => new Date(right.createdAtUtc) - new Date(left.createdAtUtc));
            render(merged);
            unreadCount = (data.unreadCount || 0) + [...liveNotifications.keys()].filter(orderId => !persistedOrders.has(orderId)).length;
            updateBadge();
            if (data.persistenceAvailable === false) {
                const notice = document.createElement("li");
                notice.className = "notification-empty";
                notice.textContent = "Notification history is not enabled yet; live alerts still work.";
                list.append(notice);
            }
        } catch {
            const empty = document.createElement("li");
            empty.className = "notification-empty";
            empty.textContent = "Notifications are temporarily unavailable.";
            list.replaceChildren(empty);
        }
    }

    async function markAllRead() {
        if (!token) return;
        const response = await fetch("/Admin/Notifications/ReadAll", {
            method: "POST", credentials: "same-origin", headers: { "RequestVerificationToken": token }
        });
        if (response.ok) {
            unreadCount = 0;
            updateBadge();
            list.querySelectorAll(".is-unread").forEach(item => {
                item.classList.remove("is-unread");
                item.classList.add("is-read");
            });
        }
    }

    function addLiveNotification(notification) {
        if (typeof notification === "string") {
            notification = { title: "New order", message: notification, createdAtUtc: new Date().toISOString(), isRead: false };
        }
        if (notification.orderId != null && seenOrders.has(String(notification.orderId))) return;
        if (notification.orderId != null) {
            seenOrders.add(String(notification.orderId));
            liveNotifications.set(String(notification.orderId), notification);
        }
        const empty = list.querySelector(".notification-empty");
        if (empty) empty.remove();
        const item = document.createElement("li");
        item.className = "admin-notification-item is-unread";
        const link = document.createElement("a");
        link.href = notification.url || `/Admin/Orders/Details/${notification.orderId}`;
        if (notification.id != null) link.dataset.notificationId = notification.id;
        const title = document.createElement("strong");
        title.textContent = notification.title || "New order";
        const message = document.createElement("span");
        message.textContent = notification.message || "An order was placed.";
        const time = document.createElement("small");
        time.textContent = new Date(notification.createdAtUtc || Date.now()).toLocaleString();
        link.append(title, message, time);
        item.append(link);
        list.prepend(item);
        unreadCount++;
        updateBadge();
    }

    bell.addEventListener("click", () => {
        panel.hidden = !panel.hidden;
        bell.setAttribute("aria-expanded", String(!panel.hidden));
    });
    clearButton.addEventListener("click", markAllRead);
    list.addEventListener("click", async event => {
        const link = event.target.closest("a[data-notification-id]");
        if (!link || !token) return;
        event.preventDefault();
        try {
            await fetch(`/Admin/Notifications/Read/${link.dataset.notificationId}`, {
                method: "POST", credentials: "same-origin", headers: { "RequestVerificationToken": token }
            });
        } finally {
            window.location.assign(link.href);
        }
    });
    document.addEventListener("click", event => {
        if (!event.target.closest(".admin-notification-wrapper")) {
            panel.hidden = true;
            bell.setAttribute("aria-expanded", "false");
        }
    });

    loadNotifications();
    if (window.signalR) {
        const connection = new signalR.HubConnectionBuilder()
            .withUrl("/notificationHub", { withCredentials: true })
            .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
            .configureLogging(signalR.LogLevel.Warning)
            .build();
        connection.on("ReceiveNotification", addLiveNotification);
        connection.onreconnecting(() => setConnectionStatus("Reconnecting…", "reconnecting"));
        connection.onreconnected(() => {
            setConnectionStatus("Live", "live");
            loadNotifications();
        });
        connection.onclose(() => setConnectionStatus("Disconnected", "offline"));
        const start = async () => {
            for (let attempt = 1; attempt <= 5; attempt++) {
                try {
                    await connection.start();
                    setConnectionStatus("Live", "live");
                    return;
                } catch (error) {
                    setConnectionStatus(`Connecting (attempt ${attempt}/5)…`, "connecting");
                    console.warn(`Admin notification connection attempt ${attempt} failed.`, error);
                    if (attempt < 5) await new Promise(resolve => setTimeout(resolve, Math.min(attempt * 2000, 10000)));
                }
            }
            setConnectionStatus("Offline", "offline");
            const empty = document.createElement("li");
            empty.className = "notification-empty";
            empty.textContent = "Live notifications could not connect. Refresh this page to retry.";
            list.prepend(empty);
        };
        start();
    } else {
        setConnectionStatus("SignalR unavailable", "offline");
        const empty = document.createElement("li");
        empty.className = "notification-empty";
        empty.textContent = "Live notification support did not load.";
        list.prepend(empty);
    }
})();
