"use strict";

// HTML elements
const bell = document.getElementById("notificationBell");
const badge = document.getElementById("notificationBadge");
const panel = document.getElementById("notificationPanel");
const notificationList = document.getElementById("notificationList");
const clearButton = document.getElementById("clearNotifications");

let unreadCount = 0;

if (!bell || !badge || !panel || !notificationList || !clearButton || !window.signalR) {
    // The notification UI is only rendered for admins, and SignalR is loaded from the shared layout.
} else {


// Update unread notification badge
function updateBadge() {
    badge.textContent = unreadCount;
    badge.hidden = unreadCount === 0;
}


// Display a received notification
function addNotification(message) {

    // Remove "No notifications yet."
    const emptyMessage =
        notificationList.querySelector(".notification-empty");

    if (emptyMessage) {
        emptyMessage.remove();
    }

    // Create notification elements
    const item = document.createElement("li");
    item.className = "notification-item";

    const messageElement = document.createElement("div");
    messageElement.className = "notification-message";
    messageElement.textContent = message;

    const timeElement = document.createElement("small");
    timeElement.className = "notification-time";
    timeElement.textContent = new Date().toLocaleTimeString();

    item.append(messageElement, timeElement);

    // Newest notification appears first
    notificationList.prepend(item);

    // Increase unread count
    unreadCount++;
    updateBadge();
}


// Open and close notification panel
bell.addEventListener("click", () => {

    panel.hidden = !panel.hidden;

    bell.setAttribute(
        "aria-expanded",
        String(!panel.hidden)
    );

    // Opening the panel marks notifications as read
    if (!panel.hidden) {
        unreadCount = 0;
        updateBadge();
    }
});


// Close panel when clicking outside
document.addEventListener("click", (event) => {

    if (!event.target.closest(".notification-wrapper")) {
        panel.hidden = true;
        bell.setAttribute("aria-expanded", "false");
    }
});


// Clear notifications
clearButton.addEventListener("click", () => {

    notificationList.replaceChildren();

    const emptyMessage = document.createElement("li");
    emptyMessage.className = "notification-empty";
    emptyMessage.textContent = "No notifications yet.";

    notificationList.appendChild(emptyMessage);

    unreadCount = 0;
    updateBadge();
});


// Create SignalR connection
const connection = new signalR.HubConnectionBuilder()
    .withUrl("/notificationHub")
    .withAutomaticReconnect()
    .configureLogging(signalR.LogLevel.Information)
    .build();


// Receive notification from server
connection.on("ReceiveNotification", (message) => {

    console.log("Notification received:", message);

    addNotification(message);
});


// Start SignalR connection
async function startConnection() {

    try {
        await connection.start();

        console.log("SignalR Connected!");
    }
    catch (error) {
        console.error("SignalR connection failed:", error);

        setTimeout(startConnection, 5000);
    }
}

connection.onreconnected(() => {
    console.log("SignalR reconnected!");
});

startConnection();
}
