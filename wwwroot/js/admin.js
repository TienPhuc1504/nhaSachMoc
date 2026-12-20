(() => {
    const app = document.querySelector("[data-admin-app]");
    const openBtn = document.querySelector("[data-sidebar-open]");
    const closeBtns = document.querySelectorAll("[data-sidebar-close]");
    const backdrop = document.querySelector(".admin-backdrop");

    function setSidebar(open) {
        if (!app) return;
        app.classList.toggle("is-sidebar-open", open);
        if (backdrop) backdrop.hidden = !open;
        if (openBtn) openBtn.setAttribute("aria-expanded", String(open));
    }

    if (openBtn) {
        openBtn.addEventListener("click", () => setSidebar(true));
    }
    closeBtns.forEach((btn) => btn.addEventListener("click", () => setSidebar(false)));

    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape" && app?.classList.contains("is-sidebar-open")) {
            setSidebar(false);
            openBtn?.focus();
        }
    });

    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    if (!reduceMotion && typeof window.gsap !== "undefined") {
        const revealTargets = document.querySelectorAll("[data-admin-reveal]");
        if (revealTargets.length > 0) {
            window.gsap.from(revealTargets, {
                opacity: 0,
                y: 12,
                duration: 0.38,
                stagger: 0.045,
                ease: "power2.out",
                clearProps: "transform,opacity"
            });
        }
    }
})();
