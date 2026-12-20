(() => {
    const stage = document.querySelector("[data-shelf3d]");
    if (!stage) return;

    const preview = document.getElementById("shelf3d-preview");
    const slots = [...stage.querySelectorAll("[data-shelf-book]")];
    if (!preview || slots.length === 0) return;

    const prevImg = document.getElementById("shelf3d-prev-img");
    const prevCat = document.getElementById("shelf3d-prev-cat");
    const prevStock = document.getElementById("shelf3d-prev-stock");
    const prevTitle = document.getElementById("shelf3d-prev-title");
    const prevAuthor = document.getElementById("shelf3d-prev-author");
    const prevDesc = document.getElementById("shelf3d-prev-desc");
    const prevPrice = document.getElementById("shelf3d-prev-price");
    const prevBookId = document.getElementById("shelf3d-prev-book-id");
    const prevAddBtn = document.getElementById("shelf3d-prev-add-btn");
    const prevDetailLink = document.getElementById("shelf3d-prev-detail");

    const gsap = window.gsap;
    let activeSlot = null;
    let pinnedSlot = null;
    let closeTimer = null;
    let isTransitioning = false;
    const prefetchedUrls = new Set();

    const prefetchUrl = (url) => {
        if (!url || prefetchedUrls.has(url)) return;
        prefetchedUrls.add(url);
        const link = document.createElement("link");
        link.rel = "prefetch";
        link.href = url;
        link.as = "document";
        document.head.appendChild(link);
    };

    const populatePreview = (slot) => {
        const d = slot.dataset;
        const stock = Number(d.stock) || 0;
        if (prevImg) {
            prevImg.src = d.cover || "";
            prevImg.alt = `Bìa sách ${d.title || ""}`;
        }
        if (prevCat) prevCat.textContent = d.category || "Sách";
        if (prevStock) {
            prevStock.textContent = stock > 0 ? `Sẵn ${stock} cuốn` : "Tạm hết hàng";
            prevStock.classList.toggle("is-out", stock <= 0);
        }
        if (prevTitle) prevTitle.textContent = d.title || "";
        if (prevAuthor) prevAuthor.textContent = d.author ? `Tác giả: ${d.author}` : "";
        if (prevDesc) prevDesc.textContent = d.desc || "";
        if (prevPrice) prevPrice.textContent = d.price || "";
        if (prevBookId) prevBookId.value = d.bookId || "";
        if (prevAddBtn) {
            prevAddBtn.disabled = stock <= 0;
            const label = prevAddBtn.querySelector("[data-btn-label]");
            if (label) label.textContent = stock > 0 ? "Thêm giỏ" : "Hết hàng";
        }
        if (prevDetailLink) {
            prevDetailLink.href = d.url || "/Books";
        }
        prefetchUrl(d.url);
    };

    const positionPreviewAbove = (slot, animateMove) => {
        const stageRect = stage.getBoundingClientRect();
        const slotRect = slot.getBoundingClientRect();
        const wasHidden = preview.hidden;
        if (wasHidden) {
            preview.hidden = false;
            preview.style.visibility = "hidden";
        }
        const cardW = preview.offsetWidth || 460;
        if (wasHidden) {
            preview.style.visibility = "";
        }

        const slotCenterX = slotRect.left - stageRect.left + slotRect.width / 2;
        const side = slot.dataset.side || (slotCenterX < stageRect.width / 2 ? "left" : "right");

        // Place card on the LEFT side for left-half books, RIGHT side for right-half books
        let desiredLeft;
        if (side === "left") {
            desiredLeft = slotCenterX - cardW * 0.28;
        } else {
            desiredLeft = slotCenterX - cardW * 0.72;
        }
        const clampedLeft = Math.max(0, Math.min(stageRect.width - cardW, desiredLeft));
        const pointerX = Math.max(28, Math.min(cardW - 28, slotCenterX - clampedLeft));

        preview.style.setProperty("--pointer-x", `${pointerX}px`);

        if (gsap && animateMove && !wasHidden) {
            gsap.to(preview, {
                left: clampedLeft,
                duration: 0.28,
                ease: "power3.out",
                overwrite: "auto"
            });
        } else {
            preview.style.left = `${clampedLeft}px`;
        }

        if (wasHidden && gsap) {
            gsap.fromTo(
                preview,
                { opacity: 0, y: 12, scale: 0.97 },
                { opacity: 1, y: 0, scale: 1, duration: 0.26, ease: "power3.out", overwrite: "auto" }
            );
        } else if (wasHidden) {
            preview.style.opacity = "1";
        }
    };

    const getRestLean = (slot) => Number(slot?.dataset?.lean) || 0;

    // Seed GSAP transform cache with each book's resting lean so first hover animates cleanly
    if (gsap) {
        slots.forEach((slot) => {
            const cuboid = slot.querySelector("[data-shelf-cuboid]");
            if (cuboid) {
                gsap.set(cuboid, { y: 0, rotation: getRestLean(slot) });
            }
        });
    }

    const resetBookTransform = (slot) => {
        if (!slot) return;
        slot.classList.remove("is-active");
        const cuboid = slot.querySelector("[data-shelf-cuboid]");
        if (cuboid && gsap) {
            gsap.to(cuboid, {
                y: 0,
                rotation: getRestLean(slot),
                duration: 0.3,
                ease: "power3.out",
                overwrite: "auto"
            });
        }
    };

    const activateBook = (slot) => {
        if (isTransitioning || !slot) return;
        if (closeTimer) {
            clearTimeout(closeTimer);
            closeTimer = null;
        }

        const switching = activeSlot && activeSlot !== slot;
        if (switching) {
            resetBookTransform(activeSlot);
        }

        activeSlot = slot;
        stage.classList.add("is-focusing");
        slot.classList.add("is-active");

        const cuboid = slot.querySelector("[data-shelf-cuboid]");
        if (cuboid && gsap) {
            gsap.to(cuboid, {
                y: -28,
                rotation: 0,
                duration: 0.32,
                ease: "power3.out",
                overwrite: "auto"
            });
        }

        populatePreview(slot);
        positionPreviewAbove(slot, Boolean(switching));
    };

    const clearActive = () => {
        if (isTransitioning) return;
        if (activeSlot) {
            resetBookTransform(activeSlot);
            activeSlot = null;
        }
        pinnedSlot = null;
        stage.classList.remove("is-focusing");

        if (!preview.hidden) {
            if (gsap) {
                gsap.to(preview, {
                    opacity: 0,
                    y: 8,
                    scale: 0.98,
                    duration: 0.18,
                    ease: "power2.in",
                    onComplete: () => {
                        if (!activeSlot) preview.hidden = true;
                    }
                });
            } else {
                preview.hidden = true;
            }
        }
    };

    const scheduleClose = () => {
        if (pinnedSlot || isTransitioning) return;
        if (closeTimer) clearTimeout(closeTimer);
        closeTimer = setTimeout(() => {
            closeTimer = null;
            if (!pinnedSlot) clearActive();
        }, 210);
    };

    const cancelClose = () => {
        if (closeTimer) {
            clearTimeout(closeTimer);
            closeTimer = null;
        }
    };

    const cleanupTransitionArtifacts = () => {
        isTransitioning = false;
        document.querySelectorAll(".shelf3d-transition, .shelf3d-vt-handoff").forEach((el) => el.remove());
        slots.forEach((s) => {
            s.style.visibility = "";
        });
    };

    window.addEventListener("pageshow", () => {
        cleanupTransitionArtifacts();
    });

    const launchBookDetailTransition = (slot, targetUrl) => {
        if (isTransitioning || !slot || !targetUrl) return;
        const bookId = slot.dataset.bookId || "";
        const coverSrc = slot.dataset.cover || "";
        if (!gsap) {
            window.location.assign(targetUrl);
            return;
        }

        isTransitioning = true;
        cancelClose();
        prefetchUrl(targetUrl);

        // Hide preview card smoothly
        if (!preview.hidden) {
            gsap.to(preview, { opacity: 0, y: -10, duration: 0.16, ease: "power2.in" });
        }

        const cuboid = slot.querySelector("[data-shelf-cuboid]");
        const slotRect = slot.getBoundingClientRect();
        const liftY = Number(gsap.getProperty(cuboid, "y")) || 0;
        const cs = getComputedStyle(slot);
        const bookW = parseFloat(cs.getPropertyValue("--w")) || slotRect.width;
        const bookH = parseFloat(cs.getPropertyValue("--h")) || slotRect.height;

        const overlay = document.createElement("div");
        overlay.className = "shelf3d-transition";
        overlay.innerHTML = `
            <div class="shelf3d-transition__backdrop"></div>
            <div class="shelf3d-transition__glow"></div>
        `;

        const actor = document.createElement("div");
        actor.className = "shelf3d-transition__actor";
        const exactFrontD = Math.round(bookH * (5 / 7));
        actor.style.setProperty("--w", cs.getPropertyValue("--w").trim());
        actor.style.setProperty("--h", cs.getPropertyValue("--h").trim());
        actor.style.setProperty("--d", `${exactFrontD}px`);
        actor.style.setProperty("--spine-bg", cs.getPropertyValue("--spine-bg").trim());
        actor.style.setProperty("--spine-ink", cs.getPropertyValue("--spine-ink").trim());
        actor.style.setProperty("--spine-band", cs.getPropertyValue("--spine-band").trim());
        actor.style.width = `${bookW}px`;
        actor.style.height = `${bookH}px`;

        const clonedBook = cuboid.cloneNode(true);
        clonedBook.removeAttribute("style");
        actor.appendChild(clonedBook);
        overlay.appendChild(actor);
        document.body.appendChild(overlay);

        // Hide original book cleanly while actor takes over
        slot.style.visibility = "hidden";

        const backdrop = overlay.querySelector(".shelf3d-transition__backdrop");
        const glow = overlay.querySelector(".shelf3d-transition__glow");

        const startX = slotRect.left;
        const startY = slotRect.top + liftY;
        const targetX = window.innerWidth / 2 - bookW / 2;
        const targetY = window.innerHeight / 2 - bookH / 2;
        // Scale uniformly in true 3D via perspective Z-depth (GSAP scale is 2D and squishes rotated Z width)
        const perspectivePx = 1650;
        const desiredH = Math.min(500, Math.max(bookH * 1.24, window.innerHeight * 0.54));
        // Cuboid rotates around Z = -exactFrontD / 2, so front cover lands at Z = targetZ - exactFrontD/2 + bookW/2
        const targetZ = Math.min(980, Math.max(180, perspectivePx * (1 - bookH / desiredH) + exactFrontD / 2 - bookW / 2));

        gsap.set(actor, { x: startX, y: startY });
        gsap.set(clonedBook, {
            y: 0,
            z: 0,
            rotateX: 0,
            rotateY: 0,
            force3D: true
        });

        const handoffAndNavigate = () => {
            const frontEl = clonedBook.querySelector(".shelf-book__front");
            const frontRect = (frontEl || actor).getBoundingClientRect();

            if (coverSrc && frontRect.width > 0 && frontRect.height > 0) {
                const handoffImg = document.createElement("img");
                handoffImg.className = "shelf3d-vt-handoff";
                handoffImg.src = coverSrc;
                handoffImg.alt = "";
                handoffImg.decoding = "sync";
                handoffImg.style.left = `${frontRect.left}px`;
                handoffImg.style.top = `${frontRect.top}px`;
                handoffImg.style.width = `${frontRect.width}px`;
                handoffImg.style.height = `${frontRect.height}px`;
                if (bookId) {
                    handoffImg.style.viewTransitionName = `book-cover-${bookId}`;
                    handoffImg.style.viewTransitionClass = "book-cover-morph";
                }
                document.body.appendChild(handoffImg);
                actor.style.visibility = "hidden";
                if (glow) glow.style.opacity = "0";

                try {
                    sessionStorage.setItem("moc_book_cover_handoff", JSON.stringify({
                        bookId,
                        src: coverSrc,
                        rect: {
                            left: frontRect.left,
                            top: frontRect.top,
                            width: frontRect.width,
                            height: frontRect.height
                        },
                        ts: Date.now()
                    }));
                } catch {}

                requestAnimationFrame(() => {
                    requestAnimationFrame(() => {
                        window.location.assign(targetUrl);
                    });
                });
                return;
            }

            window.location.assign(targetUrl);
        };

        const tl = gsap.timeline({ onComplete: handoffAndNavigate });

        tl.to(backdrop, { opacity: 1, duration: 0.36, ease: "power2.out" }, 0)
            .to(actor, {
                x: targetX,
                y: targetY,
                duration: 0.56,
                ease: "power3.inOut"
            }, 0)
            .to(clonedBook, {
                z: targetZ,
                rotateX: 0,
                rotateY: -90,
                duration: 0.58,
                ease: "power3.inOut"
            }, 0)
            .to(glow, {
                opacity: 1,
                scale: 1.04,
                duration: 0.36,
                ease: "power2.out"
            }, 0.2);
    };

    slots.forEach((slot) => {
        slot.addEventListener("mouseenter", () => {
            if (pinnedSlot && pinnedSlot !== slot) {
                pinnedSlot = null;
            }
            activateBook(slot);
        });

        slot.addEventListener("mouseleave", scheduleClose);

        slot.addEventListener("focus", () => activateBook(slot));

        slot.addEventListener("click", () => {
            if (pinnedSlot === slot) {
                launchBookDetailTransition(slot, slot.dataset.url);
            } else {
                pinnedSlot = slot;
                activateBook(slot);
            }
        });

        slot.addEventListener("keydown", (event) => {
            if (event.key === "Enter" || event.key === " ") {
                event.preventDefault();
                if (activeSlot === slot && pinnedSlot === slot) {
                    launchBookDetailTransition(slot, slot.dataset.url);
                } else {
                    pinnedSlot = slot;
                    activateBook(slot);
                }
            } else if (event.key === "Escape") {
                pinnedSlot = null;
                clearActive();
            }
        });
    });

    preview.addEventListener("mouseenter", cancelClose);
    preview.addEventListener("mouseleave", scheduleClose);

    if (prevDetailLink) {
        prevDetailLink.addEventListener("click", (event) => {
            if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
            const slot = activeSlot || pinnedSlot;
            if (!slot) return;
            event.preventDefault();
            launchBookDetailTransition(slot, prevDetailLink.href);
        });
    }

    document.addEventListener("click", (event) => {
        if (!pinnedSlot) return;
        if (!stage.contains(event.target)) {
            pinnedSlot = null;
            clearActive();
        }
    });

    window.addEventListener("resize", () => {
        if (activeSlot && !preview.hidden) {
            positionPreviewAbove(activeSlot, false);
        }
    });
})();
