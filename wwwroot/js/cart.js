"use strict";

document.addEventListener("DOMContentLoaded", async () => {

    const badge = document.getElementById("cartCountBadge");

    if (!badge) return;

    try {

        const response = await fetch("/Cart/Count");

        if (!response.ok) {
            throw new Error("Could not retrieve cart count.");
        }

        const data = await response.json();

        const count = Number(data.count) || 0;

        badge.textContent = count > 99 ? "99+" : count;

        badge.hidden = count === 0;

    }
    catch (error) {

        console.error("Cart count error:", error);

    }

});