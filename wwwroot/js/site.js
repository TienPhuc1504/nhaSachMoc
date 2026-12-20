// Storefront & Admin modern platform interactions (Dialog, Popover, :user-invalid, AJAX cart)
document.addEventListener("DOMContentLoaded", () => {
    initScrollEngine();
    initTopLayerFallbacks();
    initPasswordToggles();
    initSteppers();
    initConfirmDialogs();
    initQuickViewDialog();
    initAddressBookDialog();
    initCheckoutDelivery();
    initCheckoutPayment();
    initCopyButtons();
    initNewsletterForm();
    initPostInteractionValidation();
    initSearchPalette();
    initCatalogFilters();
    initScrollReveal();
    initStorefrontMotion();
    initAjaxCart();
    initBookCoverHandoffFallback();
});

// Track whether native Cross-Document View Transition handled page arrival
let mocNativePageRevealHandled = false;
if ("onpagereveal" in window) {
    window.addEventListener("pagereveal", (event) => {
        if (event.viewTransition) {
            mocNativePageRevealHandled = true;
            try { sessionStorage.removeItem("moc_book_cover_handoff"); } catch {}
        }
    }, { once: true });
}

// Fallback FLIP cover glide on /sach/{slug} for browsers without Cross-Document View Transitions
function initBookCoverHandoffFallback() {
    if (mocNativePageRevealHandled) return;
    const raw = (() => {
        try { return sessionStorage.getItem("moc_book_cover_handoff"); } catch { return null; }
    })();
    if (!raw) return;

    const clearStorage = () => {
        try { sessionStorage.removeItem("moc_book_cover_handoff"); } catch {}
    };

    let data;
    try { data = JSON.parse(raw); } catch { clearStorage(); return; }
    if (!data || Date.now() - (data.ts || 0) > 6000) {
        clearStorage();
        return;
    }

    const coverImg = document.querySelector("[data-detail-cover-img]");
    if (!coverImg || (data.bookId && coverImg.dataset.detailCoverImg !== String(data.bookId))) {
        clearStorage();
        return;
    }

    let handled = false;
    const runFallbackFlip = () => {
        if (handled || mocNativePageRevealHandled) return;
        handled = true;
        clearStorage();
        if (typeof window.gsap === "undefined") return;

        const targetRect = coverImg.getBoundingClientRect();
        if (!targetRect.width || !targetRect.height) return;

        const dx = data.rect.left - targetRect.left;
        const dy = data.rect.top - targetRect.top;
        const sx = data.rect.width / targetRect.width;
        const sy = data.rect.height / targetRect.height;

        window.gsap.fromTo(
            coverImg,
            { x: dx, y: dy, scaleX: sx, scaleY: sy, transformOrigin: "top left" },
            { x: 0, y: 0, scaleX: 1, scaleY: 1, duration: 0.56, ease: "power3.out", clearProps: "transform,transformOrigin" }
        );
    };

    if ("onpagereveal" in window) {
        window.addEventListener("pagereveal", (event) => {
            if (event.viewTransition) {
                handled = true;
                clearStorage();
                return;
            }
            runFallbackFlip();
        }, { once: true });
    } else {
        requestAnimationFrame(runFallbackFlip);
    }
}

function initScrollEngine() {
    const hasGsap = typeof window.gsap !== "undefined";
    const hasScrollTrigger = typeof window.ScrollTrigger !== "undefined";
    if (hasGsap && hasScrollTrigger) {
        window.gsap.registerPlugin(window.ScrollTrigger);
    }

    const reducedMotion = window.matchMedia?.("(prefers-reduced-motion: reduce)")?.matches;
    if (reducedMotion || typeof window.Lenis === "undefined") return;

    const lenis = new window.Lenis({
        lerp: 0.12,
        smoothWheel: true,
        anchors: true
    });
    window.mocLenis = lenis;

    if (hasGsap && hasScrollTrigger) {
        lenis.on("scroll", window.ScrollTrigger.update);
        window.gsap.ticker.add((time) => {
            lenis.raf(time * 1000);
        });
        window.gsap.ticker.lagSmoothing(0);
    } else {
        const raf = (time) => {
            lenis.raf(time);
            requestAnimationFrame(raf);
        };
        requestAnimationFrame(raf);
    }

    // Pause smooth scroll while any modal <dialog> is open, resume once all close.
    const syncDialogScrollLock = () => {
        if (document.querySelector("dialog[open]")) {
            lenis.stop();
        } else {
            lenis.start();
        }
    };
    const dialogObserver = new MutationObserver(syncDialogScrollLock);
    document.querySelectorAll("dialog").forEach((dlg) => {
        dialogObserver.observe(dlg, { attributes: true, attributeFilter: ["open"] });
        dlg.addEventListener("close", syncDialogScrollLock);
    });
}

let supportsDisplayTransition;
function canTransitionDisplay() {
    if (supportsDisplayTransition !== undefined) return supportsDisplayTransition;
    if (!window.CSS?.supports?.("transition-behavior", "allow-discrete") || !document.body) {
        return false;
    }
    const probe = document.createElement("div");
    probe.style.cssText = "transition: display 1s allow-discrete !important; display: block;";
    document.body.appendChild(probe);
    getComputedStyle(probe).display;
    probe.style.display = "none";
    supportsDisplayTransition = getComputedStyle(probe).display === "block";
    probe.remove();
    return supportsDisplayTransition;
}

function supportsTopLayerExit() {
    return window.CSS?.supports?.("overlay", "auto") && canTransitionDisplay();
}

async function closeTopLayer(element, isPopover = false) {
    if (!element) return;
    if (!supportsTopLayerExit()) {
        element.setAttribute("data-closing", "");
        const animations = element.getAnimations?.({ subtree: true }) || [];
        if (animations.length > 0) {
            await Promise.race([
                Promise.allSettled(animations.map((anim) => anim.finished)),
                new Promise((resolve) => setTimeout(resolve, 600))
            ]);
        }
        if (!element.hasAttribute("data-closing")) return;
        element.removeAttribute("data-closing");
    }
    if (isPopover) {
        element.hidePopover?.();
    } else if (element.open) {
        element.close();
    }
}

function initTopLayerFallbacks() {
    // Conditional Popover polyfill only when native support is missing
    if (document.getElementById("toast-region") && !Object.hasOwn(HTMLElement.prototype, "popover")) {
        import("https://unpkg.com/@oddbird/popover-polyfill@latest/dist/popover.min.js").catch(() => {});
    }

    // closedby="any" light-dismiss fallback for browsers without native closedBy
    if (!("closedBy" in HTMLDialogElement.prototype)) {
        const outside = (event, dialog) => {
            const rect = dialog.getBoundingClientRect();
            return event.clientX < rect.left || event.clientX > rect.right || event.clientY < rect.top || event.clientY > rect.bottom;
        };
        document.querySelectorAll('dialog[closedby="any"]').forEach((dialog) => {
            let pressedOutside = false;
            dialog.addEventListener("pointerdown", (event) => {
                pressedOutside = outside(event, dialog);
            });
            dialog.addEventListener("pointerup", (event) => {
                if (pressedOutside && outside(event, dialog)) {
                    closeTopLayer(dialog);
                }
            });
        });
    }

    // Intercept Esc cancel to run animated exit when top-layer exit transition needs fallback
    document.querySelectorAll("dialog.moc-dialog").forEach((dialog) => {
        dialog.addEventListener("cancel", (event) => {
            if (!supportsTopLayerExit()) {
                event.preventDefault();
                closeTopLayer(dialog);
            }
        });
        dialog.querySelectorAll("[data-dialog-close]").forEach((btn) => {
            btn.addEventListener("click", () => closeTopLayer(dialog));
        });
    });
}

function initPasswordToggles() {
    document.querySelectorAll("[data-password-toggle]").forEach((btn) => {
        const inputId = btn.getAttribute("data-password-toggle");
        const input = inputId ? document.getElementById(inputId) : null;
        if (!input) return;

        btn.addEventListener("click", () => {
            const isHidden = input.type === "password";
            input.type = isHidden ? "text" : "password";
            btn.textContent = isHidden ? "Ẩn" : "Hiện";
            btn.setAttribute("aria-pressed", String(isHidden));
        });
    });
}

function syncStepperBounds(wrap) {
    if (!wrap) return;
    const input = wrap.querySelector("input[type='number']");
    if (!input) return;
    const min = input.min !== "" ? Number(input.min) : 1;
    const max = input.max !== "" ? Number(input.max) : Infinity;
    const current = Math.min(max, Math.max(min, Number(input.value) || min));
    const decBtn = wrap.querySelector("[data-step='-1']");
    const incBtn = wrap.querySelector("[data-step='1']");
    if (decBtn) decBtn.disabled = input.disabled || current <= min;
    if (incBtn) incBtn.disabled = input.disabled || current >= max;
}

function initSteppers() {
    document.querySelectorAll("[data-stepper]").forEach(syncStepperBounds);

    document.addEventListener("click", (event) => {
        const btn = event.target.closest("[data-stepper] [data-step]");
        if (!btn || btn.disabled) return;
        const wrap = btn.closest("[data-stepper]");
        const input = wrap?.querySelector("input[type='number']");
        if (!input || input.disabled) return;

        const delta = Number(btn.getAttribute("data-step")) || 0;
        const min = input.min !== "" ? Number(input.min) : 1;
        const max = input.max !== "" ? Number(input.max) : Infinity;
        const current = Number(input.value) || min;
        const next = Math.min(max, Math.max(min, current + delta));
        if (next === current) {
            syncStepperBounds(wrap);
            return;
        }
        input.value = String(next);
        syncStepperBounds(wrap);
        input.dispatchEvent(new Event("change", { bubbles: true }));
    });
}

let pendingConfirmAction = null;
function openConfirmDialog(message, onConfirm) {
    const dialog = document.getElementById("app-confirm-dialog");
    const msgEl = document.getElementById("confirm-dialog-message");
    if (!dialog || !msgEl) {
        if (window.confirm(message)) onConfirm();
        return;
    }

    msgEl.textContent = message;
    pendingConfirmAction = onConfirm;
    dialog.returnValue = "";
    dialog.showModal();
}

function initConfirmDialogs() {
    const dialog = document.getElementById("app-confirm-dialog");
    if (dialog) {
        dialog.addEventListener("close", () => {
            const action = dialog.returnValue;
            dialog.returnValue = "";
            const callback = pendingConfirmAction;
            pendingConfirmAction = null;
            if (action === "confirm" && typeof callback === "function") {
                callback();
            }
        });
    }

    document.addEventListener("submit", (event) => {
        const form = event.target.closest("form[data-confirm]");
        if (!form) return;
        if (form.dataset.confirmBypass === "1") {
            delete form.dataset.confirmBypass;
            return;
        }

        event.preventDefault();
        const message = form.getAttribute("data-confirm");
        if (!message) return;

        openConfirmDialog(message, () => {
            if (form.hasAttribute("data-ajax-cart")) {
                submitAjaxCartForm(form);
            } else {
                form.dataset.confirmBypass = "1";
                form.requestSubmit();
            }
        });
    });
}

function initQuickViewDialog() {
    const dialog = document.getElementById("book-quickview");
    if (!dialog) return;

    const els = {
        cat: document.getElementById("qv-category"),
        coverWrap: document.getElementById("qv-cover-wrap"),
        title: document.getElementById("qv-title"),
        author: document.getElementById("qv-author"),
        price: document.getElementById("qv-price"),
        desc: document.getElementById("qv-desc"),
        stock: document.getElementById("qv-stock"),
        bookId: document.getElementById("qv-book-id"),
        qty: document.getElementById("qv-qty"),
        submit: document.getElementById("qv-submit"),
        detailsLink: document.getElementById("qv-details-link")
    };

    document.addEventListener("click", async (event) => {
        const trigger = event.target.closest("[data-quickview]");
        if (!trigger) return;

        const bookId = trigger.getAttribute("data-quickview");
        if (!bookId) return;

        try {
            trigger.setAttribute("aria-busy", "true");
            const res = await fetch(`/Books/QuickView/${encodeURIComponent(bookId)}`, {
                headers: { "X-Requested-With": "XMLHttpRequest" }
            });
            if (!res.ok) return;
            const book = await res.json();

            if (els.cat) els.cat.textContent = book.categoryName || "Sách";
            if (els.title) els.title.textContent = book.title || "";
            if (els.author) els.author.textContent = `Tác giả: ${book.author || ""}`;
            if (els.price) els.price.textContent = book.priceFormatted || "";
            if (els.desc) els.desc.textContent = book.description || "";
            if (els.detailsLink && book.detailsUrl) els.detailsLink.href = book.detailsUrl;
            if (els.bookId) els.bookId.value = String(book.id);

            if (els.coverWrap) {
                els.coverWrap.innerHTML = "";
                if (book.imagePath) {
                    const img = document.createElement("img");
                    img.src = book.imagePath;
                    img.alt = `Bìa sách ${book.title}`;
                    els.coverWrap.appendChild(img);
                } else {
                    const span = document.createElement("span");
                    span.className = "t-small muted";
                    span.textContent = "Chưa có ảnh bìa";
                    els.coverWrap.appendChild(span);
                }
            }

            const available = Number(book.availableToAdd) || 0;
            const inCart = Number(book.quantityInCart) || 0;
            if (els.stock) {
                els.stock.textContent = available > 0
                    ? `Còn ${book.stockQuantity} cuốn trong kho${inCart > 0 ? ` (trong giỏ đã có ${inCart})` : ""}.`
                    : (book.stockQuantity > 0 ? "Bạn đã thêm toàn bộ tồn kho vào giỏ hàng." : "Sách hiện tạm hết hàng.");
            }
            if (els.qty && els.submit) {
                els.qty.value = "1";
                els.qty.min = "1";
                els.qty.max = String(Math.max(1, available));
                els.qty.disabled = available <= 0;
                els.submit.disabled = available <= 0;
                const submitLabel = els.submit.querySelector("[data-btn-label]") || els.submit;
                submitLabel.textContent = available > 0 ? "Thêm vào giỏ" : "Hết hàng";
            }

            dialog.showModal();
        } finally {
            trigger.removeAttribute("aria-busy");
        }
    });
}

function initAddressBookDialog() {
    const dialog = document.getElementById("address-dialog");
    if (!dialog) return;

    const titleEl = document.getElementById("address-dialog-title");
    const submitBtn = document.getElementById("addr-submit-btn");
    const idInput = document.getElementById("addr-id");
    const labelInput = document.getElementById("addr-label");
    const recipientInput = document.getElementById("addr-recipient");
    const phoneInput = document.getElementById("addr-phone");
    const lineInput = document.getElementById("addr-line");
    const defaultCheckbox = document.getElementById("addr-default");
    const presetButtons = [...dialog.querySelectorAll("[data-label-preset]")];

    const syncLabelChips = () => {
        const current = (labelInput?.value || "").trim().toLowerCase();
        presetButtons.forEach((btn) => {
            const preset = (btn.getAttribute("data-label-preset") || "").trim().toLowerCase();
            btn.classList.toggle("is-active", preset === current);
        });
    };

    presetButtons.forEach((btn) => {
        btn.addEventListener("click", () => {
            if (!labelInput) return;
            labelInput.value = btn.getAttribute("data-label-preset") || "Nhà riêng";
            syncLabelChips();
            labelInput.focus();
        });
    });

    labelInput?.addEventListener("input", syncLabelChips);

    const openForAdd = () => {
        if (titleEl) titleEl.textContent = "Thêm địa chỉ mới";
        if (submitBtn) submitBtn.textContent = "Lưu địa chỉ";
        if (idInput) idInput.value = "0";
        if (labelInput) labelInput.value = "Nhà riêng";
        if (recipientInput) recipientInput.value = dialog.getAttribute("data-default-recipient") || "";
        if (phoneInput) phoneInput.value = dialog.getAttribute("data-default-phone") || "";
        if (lineInput) lineInput.value = "";
        if (defaultCheckbox) defaultCheckbox.checked = dialog.getAttribute("data-force-default") === "true";
        dialog.querySelectorAll(".field-error").forEach((el) => { el.textContent = ""; });
        syncLabelChips();
        dialog.showModal();
        (recipientInput && !recipientInput.value ? recipientInput : lineInput)?.focus();
    };

    const openForEdit = (trigger) => {
        if (titleEl) titleEl.textContent = "Chỉnh sửa địa chỉ";
        if (submitBtn) submitBtn.textContent = "Lưu cập nhật";
        if (idInput) idInput.value = trigger.getAttribute("data-id") || "0";
        if (labelInput) labelInput.value = trigger.getAttribute("data-label") || "Nhà riêng";
        if (recipientInput) recipientInput.value = trigger.getAttribute("data-recipient") || "";
        if (phoneInput) phoneInput.value = trigger.getAttribute("data-phone") || "";
        if (lineInput) lineInput.value = trigger.getAttribute("data-address") || "";
        if (defaultCheckbox) defaultCheckbox.checked = trigger.getAttribute("data-default") === "true";
        dialog.querySelectorAll(".field-error").forEach((el) => { el.textContent = ""; });
        syncLabelChips();
        dialog.showModal();
        recipientInput?.focus();
    };

    document.addEventListener("click", (event) => {
        const addTrigger = event.target.closest("[data-address-add]");
        if (addTrigger) {
            openForAdd();
            return;
        }
        const editTrigger = event.target.closest("[data-address-edit]");
        if (editTrigger) {
            openForEdit(editTrigger);
        }
    });

    syncLabelChips();
    if (dialog.getAttribute("data-auto-open") === "true" && !dialog.open) {
        dialog.showModal();
    }
}

function initCheckoutDelivery() {
    const form = document.querySelector("[data-checkout-form]");
    if (!form) return;

    const myselfRadio = form.querySelector("#deliver-to-myself");
    const otherRadio = form.querySelector("#deliver-to-other");
    const nameInput = form.querySelector("[name='CustomerName']");
    const phoneInput = form.querySelector("[name='Phone']");
    const addressInput = form.querySelector("[name='Address']");
    const picker = document.getElementById("saved-address-picker");
    const saveBox = document.getElementById("save-address-option");
    const saveCheckbox = document.getElementById("checkout-save-new-address");
    const labelWrap = document.getElementById("checkout-new-label-wrap");
    const labelInput = document.getElementById("checkout-new-address-label");
    const labelPresets = [...form.querySelectorAll("[data-checkout-label-preset]")];
    const pickButtons = [...form.querySelectorAll("[data-pick-address]")];
    const pickNewBtn = form.querySelector("[data-pick-new-address]");

    const profileFields = {
        name: form.getAttribute("data-profile-name") || "",
        phone: form.getAttribute("data-profile-phone") || "",
        address: form.getAttribute("data-profile-address") || ""
    };

    if (!myselfRadio || !otherRadio || !nameInput || !phoneInput || !addressInput) return;

    const syncLabelChips = () => {
        const current = (labelInput?.value || "").trim().toLowerCase();
        labelPresets.forEach((btn) => {
            const preset = (btn.getAttribute("data-checkout-label-preset") || "").trim().toLowerCase();
            btn.classList.toggle("is-active", preset === current);
        });
    };

    const setActivePickerButton = (activeBtn) => {
        [...pickButtons, pickNewBtn].filter(Boolean).forEach((btn) => {
            const isActive = btn === activeBtn;
            btn.classList.toggle("is-selected", isActive);
            btn.setAttribute("aria-pressed", String(isActive));
        });
    };

    const syncSaveOptionVisibility = (allowSave) => {
        if (!saveBox) return;
        saveBox.hidden = !allowSave;
        if (!allowSave && saveCheckbox) {
            saveCheckbox.checked = false;
        }
        if (labelWrap && saveCheckbox) {
            labelWrap.hidden = !saveCheckbox.checked;
        }
    };

    labelPresets.forEach((btn) => {
        btn.addEventListener("click", () => {
            if (!labelInput) return;
            labelInput.value = btn.getAttribute("data-checkout-label-preset") || "Nhà riêng";
            syncLabelChips();
        });
    });

    labelInput?.addEventListener("input", syncLabelChips);

    saveCheckbox?.addEventListener("change", () => {
        if (labelWrap) {
            labelWrap.hidden = !saveCheckbox.checked;
        }
    });

    pickButtons.forEach((btn) => {
        btn.addEventListener("click", () => {
            nameInput.value = btn.getAttribute("data-recipient") || "";
            phoneInput.value = btn.getAttribute("data-phone") || "";
            addressInput.value = btn.getAttribute("data-address") || "";
            setActivePickerButton(btn);
            syncSaveOptionVisibility(false);
        });
    });

    pickNewBtn?.addEventListener("click", () => {
        nameInput.value = "";
        phoneInput.value = "";
        addressInput.value = "";
        setActivePickerButton(pickNewBtn);
        syncSaveOptionVisibility(true);
        nameInput.focus();
    });

    [nameInput, phoneInput, addressInput].forEach((field) => {
        field.addEventListener("input", () => {
            if (!otherRadio.checked) return;
            const matched = pickButtons.find((btn) =>
                (btn.getAttribute("data-recipient") || "").trim() === nameInput.value.trim()
                && (btn.getAttribute("data-phone") || "").trim() === phoneInput.value.trim()
                && (btn.getAttribute("data-address") || "").trim() === addressInput.value.trim()
            );
            if (matched) {
                setActivePickerButton(matched);
                syncSaveOptionVisibility(false);
            } else {
                setActivePickerButton(pickNewBtn);
                syncSaveOptionVisibility(true);
            }
        });
    });

    myselfRadio.addEventListener("change", () => {
        if (!myselfRadio.checked) return;
        if (picker) picker.hidden = true;
        syncSaveOptionVisibility(false);
        if (profileFields.name) nameInput.value = profileFields.name;
        if (profileFields.phone) phoneInput.value = profileFields.phone;
        if (profileFields.address) addressInput.value = profileFields.address;
    });

    otherRadio.addEventListener("change", () => {
        if (!otherRadio.checked) return;
        if (picker) picker.hidden = false;
        if (nameInput.value.trim() === profileFields.name) nameInput.value = "";
        if (phoneInput.value.trim() === profileFields.phone) phoneInput.value = "";
        if (addressInput.value.trim() === profileFields.address) addressInput.value = "";
        setActivePickerButton(pickNewBtn);
        syncSaveOptionVisibility(true);
    });

    syncLabelChips();
    if (myselfRadio.checked) {
        if (picker) picker.hidden = true;
        syncSaveOptionVisibility(false);
    } else {
        if (picker) picker.hidden = false;
        syncSaveOptionVisibility(true);
    }
}

function initCheckoutPayment() {
    const form = document.querySelector("[data-checkout-form]");
    if (!form) return;

    const methodRadios = [...form.querySelectorAll("input[name='PaymentMethod']")];
    const codPanel = document.getElementById("payment-panel-cod");
    const vnpayPanel = document.getElementById("payment-panel-vnpay");
    const paypalPanel = document.getElementById("payment-panel-paypal");
    const codSubmitBtn = document.getElementById("cod-submit-btn");
    const vnpaySubmitBtn = document.getElementById("vnpay-submit-btn");
    const summaryLabel = document.getElementById("summary-payment-label");
    const summaryUsdRow = document.getElementById("summary-usd-row");
    const paypalStatus = document.getElementById("paypal-status");
    const paypalContainer = document.getElementById("paypal-button-container");

    const createUrl = form.getAttribute("data-paypal-create-url");
    const captureUrl = form.getAttribute("data-paypal-capture-url");
    const paypalEnabled = form.getAttribute("data-paypal-enabled") === "true";
    const reducedMotion = window.matchMedia?.("(prefers-reduced-motion: reduce)")?.matches;

    let paypalRendered = false;
    let isSubmittingForm = false;

    const setStatus = (message, variant = "info") => {
        if (!paypalStatus) return;
        if (!message) {
            paypalStatus.hidden = true;
            paypalStatus.textContent = "";
            paypalStatus.className = "paypal-status";
            return;
        }
        paypalStatus.hidden = false;
        paypalStatus.textContent = message;
        paypalStatus.className = `paypal-status${variant === "error" ? " paypal-status--error" : variant === "success" ? " paypal-status--success" : ""}`;
    };

    const getAntiForgeryToken = () =>
        form.querySelector("input[name='__RequestVerificationToken']")?.value || "";

    const readCheckoutPayload = () => ({
        customerName: form.querySelector("[name='CustomerName']")?.value?.trim() || "",
        phone: form.querySelector("[name='Phone']")?.value?.trim() || "",
        address: form.querySelector("[name='Address']")?.value?.trim() || "",
        note: form.querySelector("[name='Note']")?.value?.trim() || null,
        deliverToMyself: Boolean(form.querySelector("#deliver-to-myself")?.checked),
        saveNewAddress: Boolean(form.querySelector("#checkout-save-new-address")?.checked),
        newAddressLabel: form.querySelector("#checkout-new-address-label")?.value?.trim() || "Nhà riêng",
        paymentMethod: 1
    });

    const validateShippingFields = () => {
        const fields = [
            form.querySelector("[name='CustomerName']"),
            form.querySelector("[name='Phone']"),
            form.querySelector("[name='Address']"),
            form.querySelector("[name='Note']")
        ].filter(Boolean);

        let firstInvalid = null;
        for (const field of fields) {
            if (!field.checkValidity()) {
                field.setAttribute("aria-invalid", "true");
                field.classList.add("user-invalid-fallback");
                if (!firstInvalid) firstInvalid = field;
            }
        }

        if (firstInvalid) {
            firstInvalid.focus();
            firstInvalid.reportValidity?.();
            setStatus("Vui lòng điền đầy đủ và chính xác thông tin người nhận trước khi thanh toán PayPal.", "error");
            showToast("Vui lòng kiểm tra lại thông tin giao hàng.", "error");
            return false;
        }

        setStatus("");
        return true;
    };

    const renderPayPalButtons = () => {
        if (paypalRendered || !paypalEnabled || !paypalContainer || !createUrl || !captureUrl) return;
        const loadingEl = document.getElementById("paypal-loading");
        if (typeof window.paypal === "undefined") {
            if (loadingEl) loadingEl.hidden = true;
            setStatus("Không tải được SDK PayPal. Vui lòng kiểm tra kết nối mạng và tải lại trang.", "error");
            return;
        }

        paypalRendered = true;
        const buttons = window.paypal.Buttons({
            style: {
                layout: "vertical",
                color: "gold",
                shape: "rect",
                label: "paypal",
                height: 48
            },
            onClick: (_data, actions) => {
                if (!validateShippingFields()) {
                    return actions.reject();
                }
                return actions.resolve();
            },
            createOrder: async () => {
                setStatus("Đang khởi tạo giao dịch PayPal...");
                const response = await fetch(createUrl, {
                    method: "POST",
                    headers: {
                        "Content-Type": "application/json",
                        "RequestVerificationToken": getAntiForgeryToken(),
                        "X-Requested-With": "XMLHttpRequest"
                    },
                    body: JSON.stringify(readCheckoutPayload())
                });

                const result = await response.json().catch(() => ({}));
                if (!response.ok || !result.id) {
                    const msg = result.message || "Không thể tạo đơn thanh toán PayPal.";
                    setStatus(msg, "error");
                    showToast(msg, "error");
                    throw new Error(msg);
                }

                setStatus("Đã mở cổng PayPal. Vui lòng đăng nhập và xác nhận thanh toán.");
                return result.id;
            },
            onApprove: async (data) => {
                setStatus("Đang xác nhận giao dịch với PayPal...");
                const url = `${captureUrl}?orderId=${encodeURIComponent(data.orderID)}`;
                const response = await fetch(url, {
                    method: "POST",
                    headers: {
                        "Content-Type": "application/json",
                        "RequestVerificationToken": getAntiForgeryToken(),
                        "X-Requested-With": "XMLHttpRequest"
                    },
                    body: JSON.stringify(readCheckoutPayload())
                });

                const result = await response.json().catch(() => ({}));
                if (!response.ok || !result.success) {
                    const msg = result.message || "Không thể xác nhận thanh toán PayPal.";
                    setStatus(msg, "error");
                    showToast(msg, "error");
                    return;
                }

                setStatus("Thanh toán thành công! Đang chuyển tới biên lai đơn hàng...", "success");
                if (result.redirectUrl) {
                    window.location.assign(result.redirectUrl);
                }
            },
            onCancel: () => {
                setStatus("Bạn đã hủy cửa sổ thanh toán PayPal. Giỏ hàng vẫn được giữ nguyên.", "info");
                showToast("Đã hủy phiên thanh toán PayPal.", "error");
            },
            onError: (err) => {
                console.error("PayPal Checkout error:", err);
                setStatus("Có lỗi xảy ra trong quá trình thanh toán PayPal. Vui lòng thử lại hoặc chọn COD.", "error");
                showToast("Thanh toán PayPal chưa hoàn tất.", "error");
            }
        });
        Promise.resolve(buttons.render("#paypal-button-container"))
            .finally(() => {
                if (loadingEl) loadingEl.remove();
            });
    };

    const animatePanelReveal = (panel) => {
        if (!panel || reducedMotion || typeof window.gsap === "undefined") return;
        window.gsap.fromTo(
            panel,
            { y: 10, opacity: 0.45 },
            { y: 0, opacity: 1, duration: 0.28, ease: "power2.out", clearProps: "transform,opacity" }
        );
    };

    const syncPaymentView = (animate = false) => {
        const selected = form.querySelector("input[name='PaymentMethod']:checked")?.value || "Cod";
        const isPayPal = paypalEnabled && selected === "PayPal";
        const isVnPay = Boolean(vnpayPanel) && selected === "VnPay";
        const isCod = !isPayPal && !isVnPay;

        methodRadios.forEach((radio) => {
            radio.setAttribute("aria-expanded", String(radio.checked));
        });

        if (codPanel) codPanel.hidden = !isCod;
        if (vnpayPanel) vnpayPanel.hidden = !isVnPay;
        if (paypalPanel) paypalPanel.hidden = !isPayPal;
        if (summaryUsdRow) summaryUsdRow.hidden = !isPayPal;
        if (summaryLabel) {
            summaryLabel.textContent = isPayPal
                ? "Tổng thanh toán (PayPal)"
                : isVnPay
                    ? "Tổng thanh toán (VNPAY)"
                    : "Tổng thanh toán (COD)";
        }

        if (isPayPal) {
            renderPayPalButtons();
            if (animate) animatePanelReveal(paypalPanel);
        } else if (isVnPay && animate) {
            animatePanelReveal(vnpayPanel);
        } else if (animate) {
            animatePanelReveal(codPanel);
        }
    };

    methodRadios.forEach((radio) => {
        radio.addEventListener("change", () => syncPaymentView(true));
    });

    form.addEventListener("submit", (event) => {
        const selected = form.querySelector("input[name='PaymentMethod']:checked")?.value || "Cod";
        if (selected === "PayPal") {
            event.preventDefault();
            if (validateShippingFields()) {
                setStatus("Vui lòng nhấn nút PayPal bên dưới để thanh toán.", "info");
            }
            return;
        }

        if (!form.checkValidity()) {
            const firstInvalid = form.querySelector(":invalid");
            firstInvalid?.focus();
            return;
        }

        if (isSubmittingForm) {
            event.preventDefault();
            return;
        }

        isSubmittingForm = true;
        if (selected === "VnPay" && vnpaySubmitBtn) {
            vnpaySubmitBtn.disabled = true;
            (vnpaySubmitBtn.querySelector("[data-btn-label]") || vnpaySubmitBtn).textContent = "Đang chuyển sang cổng VNPAY...";
        } else if (codSubmitBtn) {
            codSubmitBtn.disabled = true;
            (codSubmitBtn.querySelector("[data-btn-label]") || codSubmitBtn).textContent = "Đang xử lý đơn hàng...";
        }
    });

    syncPaymentView(false);
}

// Declarative Invoker Commands copy-link button with progressive fallback (copy-button)
function initCopyButtons() {
    const timers = new WeakMap();
    let lastMessage = "";

    const legacyCopy = (text) => {
        const previousFocus = document.activeElement;
        const field = Object.assign(document.createElement("textarea"), { value: text });
        field.setAttribute("readonly", "");
        field.style.cssText = "position:fixed;inset-block-start:0;opacity:0";
        document.body.append(field);
        field.select();
        try {
            return document.execCommand("copy");
        } finally {
            field.remove();
            previousFocus?.focus?.({ preventScroll: true });
        }
    };

    const reportCopy = (button, ok) => {
        const tip = button.nextElementSibling;
        clearTimeout(timers.get(button));
        button.removeAttribute("data-copied");
        button.removeAttribute("data-failed");

        let message = ok ? (button.dataset.copySuccess || "Đã sao chép liên kết") : "Không thể sao chép";
        if (message === lastMessage) message += "\u00A0";
        lastMessage = message;

        if (tip) tip.textContent = "";
        void button.offsetWidth;
        button.setAttribute(ok ? "data-copied" : "data-failed", "");
        if (tip) {
            requestAnimationFrame(() => {
                tip.textContent = message;
            });
        }

        timers.set(button, setTimeout(() => {
            button.removeAttribute("data-copied");
            button.removeAttribute("data-failed");
            if (tip) tip.textContent = "";
        }, 2200));
    };

    const runCopy = async (button, target) => {
        if (!button || !target) return;
        const text = target.matches("input, textarea")
            ? target.value.trim()
            : target.innerText.trim();
        if (!text) return;

        try {
            if (navigator.clipboard?.writeText) {
                await navigator.clipboard.writeText(text);
            } else if (!legacyCopy(text)) {
                throw new Error("Copy failed");
            }
            reportCopy(button, true);
        } catch {
            if (legacyCopy(text)) {
                reportCopy(button, true);
            } else {
                reportCopy(button, false);
            }
        }
    };

    if ("CommandEvent" in window) {
        document.addEventListener("command", (event) => {
            if (event.command === "--copy") {
                runCopy(event.source, event.target);
            }
        }, true);
    } else {
        document.addEventListener("click", (event) => {
            if (event.defaultPrevented) return;
            const button = event.target.closest('button[command="--copy"]');
            if (!button) return;
            const targetId = button.getAttribute("commandfor");
            const target = targetId ? document.getElementById(targetId) : null;
            if (target) runCopy(button, target);
        });
    }
}

// AJAX MailChimp newsletter subscription (stays on site, never redirects to MailChimp)
function initNewsletterForm() {
    const form = document.querySelector("form[data-newsletter-form]");
    if (!form) return;

    const emailInput = form.querySelector("input[name='Email']");
    const submitBtn = form.querySelector("button[type='submit']");
    const submitLabelEl = submitBtn?.querySelector("[data-btn-label]") || submitBtn;
    const statusEl = document.getElementById("newsletter-status");
    const defaultLabel = submitLabelEl?.textContent?.trim() || "Đăng ký nhận tin";

    const setStatus = (message, variant = "info") => {
        if (!statusEl) return;
        if (!message) {
            statusEl.hidden = true;
            statusEl.textContent = "";
            statusEl.className = "newsletter-status";
            return;
        }
        statusEl.hidden = false;
        statusEl.textContent = message;
        statusEl.className = `newsletter-status${variant === "success" ? " newsletter-status--success" : variant === "error" ? " newsletter-status--error" : ""}`;
    };

    form.addEventListener("submit", async (event) => {
        event.preventDefault();
        if (!emailInput) return;

        if (!emailInput.checkValidity()) {
            emailInput.setAttribute("aria-invalid", "true");
            emailInput.classList.add("user-invalid-fallback");
            emailInput.focus();
            emailInput.reportValidity?.();
            setStatus("Vui lòng nhập địa chỉ email hợp lệ.", "error");
            return;
        }

        emailInput.setAttribute("aria-invalid", "false");
        emailInput.classList.remove("user-invalid-fallback");
        setStatus("Đang gửi đăng ký bản tin...");
        if (submitBtn) {
            submitBtn.disabled = true;
            if (submitLabelEl) submitLabelEl.textContent = "Đang gửi...";
        }

        try {
            const response = await fetch(form.action, {
                method: "POST",
                body: new FormData(form),
                headers: {
                    "X-Requested-With": "XMLHttpRequest",
                    Accept: "application/json"
                }
            });

            const data = await response.json().catch(() => ({}));
            const msg = data.message || (response.ok
                ? "Đăng ký nhận bản tin thành công!"
                : "Không thể hoàn tất đăng ký lúc này. Vui lòng thử lại.");

            if (response.ok && data.success) {
                setStatus(msg, "success");
                showToast(msg, "success");
                emailInput.value = "";
            } else {
                setStatus(msg, "error");
                showToast(msg, "error");
                emailInput.focus();
            }
        } catch {
            const fallbackMsg = "Không thể kết nối tới máy chủ. Vui lòng thử lại sau.";
            setStatus(fallbackMsg, "error");
            showToast(fallbackMsg, "error");
        } finally {
            if (submitBtn) {
                submitBtn.disabled = false;
                if (submitLabelEl) submitLabelEl.textContent = defaultLabel;
            }
        }
    });
}

// Consistent ARIA sync + :user-invalid fallback (validate-input-after-interaction)
function initPostInteractionValidation() {
    const announcer = document.getElementById("a11y-announcer");
    const supportsUserInvalid = CSS.supports?.("selector(:user-invalid)");
    const dirtyState = new WeakMap();
    const flagged = new WeakSet();
    let announceTimer;

    const announceText = (text) => {
        if (!text) return;
        if (typeof document.ariaNotify === "function") {
            document.ariaNotify(text);
            return;
        }
        if (!announcer) return;
        clearTimeout(announceTimer);
        announcer.textContent = "";
        announceTimer = setTimeout(() => {
            announcer.textContent = text;
        }, 450);
    };

    const syncAria = (el, shouldAnnounce = false) => {
        if (!el.matches?.("input.input, select.select, textarea.textarea")) return;
        let isInvalid;
        if (supportsUserInvalid) {
            isInvalid = el.matches(":user-invalid");
        } else {
            isInvalid = el.classList.contains("user-invalid-fallback");
        }

        if (isInvalid) {
            el.setAttribute("aria-invalid", "true");
            flagged.add(el);
            if (shouldAnnounce && el.validationMessage) {
                announceText(el.validationMessage);
            }
        } else if (flagged.has(el) || el.getAttribute("aria-invalid") !== "true") {
            el.setAttribute("aria-invalid", "false");
            flagged.delete(el);
        }
    };

    document.querySelectorAll("input.input, select.select, textarea.textarea").forEach((el) => {
        if (!el.hasAttribute("aria-invalid")) {
            el.setAttribute("aria-invalid", "false");
        }
    });

    document.addEventListener("blur", (event) => {
        const el = event.target;
        if (!supportsUserInvalid && el.matches?.("input.input, select.select, textarea.textarea")) {
            const state = dirtyState.get(el) || { interacted: false, blurred: false };
            state.blurred = true;
            dirtyState.set(el, state);
            if (state.interacted) {
                const valid = el.validity.valid;
                el.classList.toggle("user-invalid-fallback", !valid);
                el.classList.toggle("user-valid-fallback", valid);
            }
        }
        syncAria(el, true);
    }, true);

    document.addEventListener("input", (event) => {
        const el = event.target;
        if (!supportsUserInvalid && el.matches?.("input.input, select.select, textarea.textarea")) {
            const state = dirtyState.get(el) || { interacted: false, blurred: false };
            state.interacted = true;
            dirtyState.set(el, state);
            if (state.blurred) {
                const valid = el.validity.valid;
                el.classList.toggle("user-invalid-fallback", !valid);
                el.classList.toggle("user-valid-fallback", valid);
            }
        }
        if (el.hasAttribute?.("aria-invalid")) syncAria(el, false);
    });

    document.addEventListener("change", (event) => syncAria(event.target, true), true);
    document.addEventListener("invalid", (event) => {
        const el = event.target;
        if (!supportsUserInvalid && el.matches?.("input.input, select.select, textarea.textarea")) {
            dirtyState.set(el, { interacted: true, blurred: true });
            el.classList.add("user-invalid-fallback");
        }
        syncAria(el, false);
    }, true);
}

const cartUpdateTimers = new WeakMap();
const cartUpdateControllers = new WeakMap();

function initAjaxCart() {
    document.addEventListener("submit", async (event) => {
        if (event.defaultPrevented) return;
        const form = event.target.closest("form[data-ajax-cart]");
        if (!form) return;

        event.preventDefault();
        await submitAjaxCartForm(form);
    });

    document.addEventListener("change", (event) => {
        const input = event.target.closest("form[data-ajax-cart='update'] input[name='quantity']");
        if (!input) return;
        const form = input.closest("form[data-ajax-cart='update']");
        if (!form) return;

        const min = input.min !== "" ? Number(input.min) : 1;
        const max = input.max !== "" ? Number(input.max) : Infinity;
        const parsed = parseInt(input.value, 10);
        const clamped = Number.isFinite(parsed) ? Math.min(max, Math.max(min, parsed)) : min;
        input.value = String(clamped);
        syncStepperBounds(input.closest("[data-stepper]"));

        const existingTimer = cartUpdateTimers.get(form);
        if (existingTimer) clearTimeout(existingTimer);
        cartUpdateTimers.set(form, setTimeout(() => {
            cartUpdateTimers.delete(form);
            submitAjaxCartForm(form, { silentSuccess: true });
        }, 140));
    });
}

async function submitAjaxCartForm(form, options = {}) {
    const mode = form.getAttribute("data-ajax-cart");
    const submitBtn = form.querySelector("button[type='submit']");
    const submitLabelEl = submitBtn?.querySelector("[data-btn-label]") || submitBtn;
    const originalText = submitLabelEl ? submitLabelEl.textContent : "";
    const row = mode === "update" ? form.closest("[data-cart-row]") : null;
    const flySource = mode === "add" ? resolveCartFlySource(form) : null;
    if (submitBtn) submitBtn.disabled = true;
    if (row) row.classList.add("is-updating");

    let controller = null;
    if (mode === "update") {
        cartUpdateControllers.get(form)?.abort();
        controller = new AbortController();
        cartUpdateControllers.set(form, controller);
    }

    try {
        const response = await fetch(form.action, {
            method: "POST",
            body: new FormData(form),
            headers: { "X-Requested-With": "XMLHttpRequest" },
            signal: controller?.signal
        });
        if (!response.ok) {
            form.submit();
            return;
        }

        const data = await response.json();

        // Suppress toasts behind open modal dialogs unless closing QuickView first
        const qvDialog = document.getElementById("book-quickview");
        if (qvDialog?.open && form.id === "qv-add-form" && data.success) {
            await closeTopLayer(qvDialog);
        }

        if (mode === "add" && data.success) {
            animateFlyToCart(flySource, data.cartCount);
            if (data.message) {
                const announcer = document.getElementById("a11y-announcer");
                if (typeof document.ariaNotify === "function") {
                    document.ariaNotify(data.message);
                } else if (announcer) {
                    announcer.textContent = data.message;
                }
            }
        } else {
            updateNavCartCount(data.cartCount);
            const suppressToast = options.silentSuccess || (mode === "remove" && data.success);
            if (!data.success || !suppressToast) {
                showToast(data.message, data.success ? "success" : "error");
            } else if (data.message) {
                const announcer = document.getElementById("a11y-announcer");
                if (typeof document.ariaNotify === "function") {
                    document.ariaNotify(data.message);
                } else if (announcer) {
                    announcer.textContent = data.message;
                }
            }
        }

        if (mode === "update") {
            const subEl = row?.querySelector("[data-cart-subtotal]");
            const qtyInput = form.querySelector("input[name='quantity']");
            if (data.success && subEl && data.itemSubtotal) subEl.textContent = data.itemSubtotal;
            if (!data.success && qtyInput && data.itemQuantity) qtyInput.value = data.itemQuantity;
            syncStepperBounds(form.querySelector("[data-stepper]"));
            updateCartSummaryTotal(data.totalAmount);
        } else if (mode === "remove" && data.success) {
            const removedRow = form.closest("[data-cart-row]");
            updateCartSummaryTotal(data.totalAmount);
            animateRemoveCartRow(removedRow, () => {
                if (data.isEmpty) {
                    window.location.reload();
                }
            });
        } else if (mode === "clear" && data.success) {
            window.location.reload();
        } else if (mode === "add" && data.success && form.hasAttribute("data-detail-add")) {
            const qtyInput = document.getElementById("detail-quantity");
            const noteEl = document.getElementById("detail-cart-note");
            if (noteEl && typeof data.quantityInCart === "number") {
                noteEl.textContent = `Hiện có ${data.quantityInCart} cuốn trong giỏ hàng.`;
            }
            if (qtyInput && typeof data.availableToAdd === "number") {
                if (data.availableToAdd <= 0) {
                    if (submitLabelEl) submitLabelEl.textContent = "Đã đạt giới hạn tồn kho";
                    qtyInput.disabled = true;
                    return;
                }
                qtyInput.max = String(data.availableToAdd);
                if (Number(qtyInput.value) > data.availableToAdd) {
                    qtyInput.value = String(data.availableToAdd);
                }
            }
        }
    } catch (err) {
        if (err?.name === "AbortError") return;
        form.submit();
        return;
    } finally {
        if (row && (!controller || cartUpdateControllers.get(form) === controller)) {
            row.classList.remove("is-updating");
        }
        if (submitBtn && submitLabelEl?.textContent !== "Đã đạt giới hạn tồn kho") {
            submitBtn.disabled = false;
            if (originalText && submitLabelEl) submitLabelEl.textContent = originalText;
        }
    }
}

function updateNavCartCount(count) {
    if (typeof count !== "number") return;
    document.querySelectorAll("[data-cart-count]").forEach((el) => {
        el.textContent = String(count);
    });
}

function resolveCartFlySource(form) {
    let el = null;
    if (form.id === "qv-add-form") {
        el = document.querySelector("#qv-cover-wrap img") || document.getElementById("qv-cover-wrap");
    } else if (form.id === "shelf3d-prev-add-form") {
        el = document.getElementById("shelf3d-prev-img") || form;
    } else if (form.hasAttribute("data-detail-add")) {
        el = document.querySelector(".detail-cover img") || document.querySelector(".detail-cover");
    } else {
        const tile = form.closest(".book-tile");
        el = tile?.querySelector(".book-tile__media img") || tile?.querySelector(".book-tile__media");
    }

    if (!el) {
        el = form.querySelector("button[type='submit']") || form;
    }

    const rect = el.getBoundingClientRect();
    if (!rect || (rect.width === 0 && rect.height === 0)) {
        return null;
    }

    const imgSrc = el.tagName === "IMG" ? (el.currentSrc || el.getAttribute("src") || "") : "";
    return {
        cx: rect.left + rect.width / 2,
        cy: rect.top + rect.height / 2,
        width: rect.width,
        height: rect.height,
        imgSrc
    };
}

function getVisibleCartTarget() {
    const candidates = [...document.querySelectorAll("[data-cart-target]")];
    return candidates.find((el) => {
        const style = getComputedStyle(el);
        return style.display !== "none" && style.visibility !== "hidden" && el.getBoundingClientRect().width > 0;
    }) || null;
}

function revealHeaderForCart() {
    const nav = document.querySelector(".nav");
    if (!nav) return 0;

    window.__keepNavRevealedUntil = performance.now() + 2200;
    const navRectBefore = nav.getBoundingClientRect();
    const wasTucked = nav.classList.contains("nav--tucked") || navRectBefore.top < -2;
    nav.classList.remove("nav--tucked");
    document.body.classList.remove("is-nav-tucked");
    return wasTucked && navRectBefore.top < 0 ? -navRectBefore.top : 0;
}

let cartImpactTimer = null;
function triggerCartImpact(targetEl, cartCount, reducedMotion) {
    updateNavCartCount(cartCount);

    const targets = document.querySelectorAll("[data-cart-target]");
    const badges = document.querySelectorAll("[data-cart-target] .nav__cart-count");

    if (cartImpactTimer) clearTimeout(cartImpactTimer);
    targets.forEach((el) => el.classList.remove("is-receiving"));
    badges.forEach((el) => el.classList.remove("is-bumped"));
    // Force reflow so rapid consecutive adds re-trigger CSS pulse ring cleanly
    if (targetEl) void targetEl.offsetWidth;

    targets.forEach((el) => el.classList.add("is-receiving"));
    badges.forEach((el) => el.classList.add("is-bumped"));

    if (!reducedMotion && targetEl && typeof window.gsap !== "undefined") {
        const gsap = window.gsap;
        const iconEl = targetEl.querySelector("[data-cart-icon]");
        const badgeEl = targetEl.querySelector(".nav__cart-count");

        if (iconEl) {
            gsap.killTweensOf(iconEl);
            gsap.timeline()
                .to(iconEl, { scale: 1.26, rotation: -16, duration: 0.11, ease: "power2.out" })
                .to(iconEl, { scale: 0.92, rotation: 11, duration: 0.11, ease: "power2.inOut" })
                .to(iconEl, { scale: 1.08, rotation: -5, duration: 0.09, ease: "power2.inOut" })
                .to(iconEl, { scale: 1, rotation: 0, duration: 0.12, ease: "power2.out", clearProps: "transform" });
        }

        if (badgeEl) {
            gsap.killTweensOf(badgeEl);
            gsap.timeline()
                .fromTo(badgeEl, { scale: 0.82 }, { scale: 1.32, duration: 0.15, ease: "back.out(3)" })
                .to(badgeEl, { scale: 1, duration: 0.22, ease: "power2.out", clearProps: "transform" });
        }
    }

    cartImpactTimer = setTimeout(() => {
        targets.forEach((el) => el.classList.remove("is-receiving"));
        badges.forEach((el) => el.classList.remove("is-bumped"));
        cartImpactTimer = null;
    }, 760);
}

function animateFlyToCart(flySource, cartCount) {
    const reducedMotion = window.matchMedia?.("(prefers-reduced-motion: reduce)")?.matches;
    const navOffsetY = revealHeaderForCart();
    const targetEl = getVisibleCartTarget();

    if (reducedMotion || !flySource || !targetEl || typeof window.gsap === "undefined") {
        triggerCartImpact(targetEl, cartCount, true);
        return;
    }

    const iconEl = targetEl.querySelector("[data-cart-icon]") || targetEl;
    const targetRect = iconEl.getBoundingClientRect();
    const endX = targetRect.left + targetRect.width / 2;
    const endY = targetRect.top + targetRect.height / 2 + navOffsetY;

    const aspect = flySource.width > 0 && flySource.height > 0 ? flySource.height / flySource.width : 1.4;
    const cloneW = flySource.imgSrc ? Math.min(132, Math.max(54, flySource.width * 0.72)) : 44;
    const cloneH = flySource.imgSrc ? Math.min(184, Math.max(72, cloneW * aspect)) : 56;

    const clone = document.createElement("div");
    clone.className = flySource.imgSrc ? "fly-to-cart" : "fly-to-cart fly-to-cart--fallback";
    clone.setAttribute("aria-hidden", "true");
    clone.style.width = `${cloneW}px`;
    clone.style.height = `${cloneH}px`;

    if (flySource.imgSrc) {
        const img = document.createElement("img");
        img.src = flySource.imgSrc;
        img.alt = "";
        clone.appendChild(img);
    } else {
        clone.innerHTML = `<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M2 5.5A2.5 2.5 0 0 1 4.5 3H11a3 3 0 0 1 3 3v14a2.5 2.5 0 0 0-2.5-2.5H2V5.5z"/><path d="M22 5.5A2.5 2.5 0 0 0 19.5 3H13a3 3 0 0 0-3 3v14a2.5 2.5 0 0 1 2.5-2.5H22V5.5z"/></svg>`;
    }

    document.body.appendChild(clone);

    const startX = flySource.cx;
    const startY = flySource.cy;
    const dist = Math.hypot(endX - startX, endY - startY);
    const ctrlX = (startX + endX) / 2;
    const ctrlY = Math.max(cloneH * 0.35 + 16, Math.min(startY, endY) - Math.min(120, Math.max(48, dist * 0.2)));
    const gsap = window.gsap;

    const placeAt = (t) => {
        const omt = 1 - t;
        const x = omt * omt * startX + 2 * omt * t * ctrlX + t * t * endX;
        const y = omt * omt * startY + 2 * omt * t * ctrlY + t * t * endY;
        const scale = 1 - 0.82 * Math.pow(t, 1.12);
        const rotation = -12 * Math.sin(t * Math.PI);
        const opacity = t > 0.82 ? Math.max(0, 1 - (t - 0.82) / 0.18) : 1;
        gsap.set(clone, {
            x: x - cloneW / 2,
            y: y - cloneH / 2,
            scale,
            rotation,
            opacity
        });
    };

    placeAt(0);
    let landed = false;
    const state = { t: 0 };

    gsap.to(state, {
        t: 1,
        duration: 0.62,
        ease: "power2.inOut",
        onUpdate: () => {
            placeAt(state.t);
            if (!landed && state.t >= 0.82) {
                landed = true;
                triggerCartImpact(targetEl, cartCount, false);
            }
        },
        onComplete: () => {
            clone.remove();
            if (!landed) {
                landed = true;
                triggerCartImpact(targetEl, cartCount, false);
            }
        }
    });
}

function updateCartSummaryTotal(totalText) {
    if (!totalText) return;
    document.querySelectorAll("[data-cart-total]").forEach((el) => {
        el.textContent = totalText;
    });
}

function animateRemoveCartRow(removedRow, onComplete) {
    const finish = () => {
        if (typeof onComplete === "function") onComplete();
    };

    if (!removedRow) {
        finish();
        return;
    }

    const reducedMotion = window.matchMedia?.("(prefers-reduced-motion: reduce)")?.matches;
    if (reducedMotion || typeof window.gsap === "undefined") {
        removedRow.remove();
        finish();
        return;
    }

    const gsap = window.gsap;
    const container = removedRow.parentElement;
    if (!container) {
        removedRow.remove();
        finish();
        return;
    }

    removedRow.setAttribute("data-removing", "1");
    removedRow.style.pointerEvents = "none";

    const hasFollowingAtStart = [...container.querySelectorAll("[data-cart-row]:not([data-removing='1'])")]
        .some((row) => Boolean(removedRow.compareDocumentPosition(row) & Node.DOCUMENT_POSITION_FOLLOWING));

    if (!hasFollowingAtStart) {
        const currentHeight = removedRow.getBoundingClientRect().height;
        gsap.set(removedRow, { height: currentHeight, overflow: "hidden" });
        gsap.to(removedRow, {
            opacity: 0,
            x: -24,
            height: 0,
            paddingTop: 0,
            paddingBottom: 0,
            borderBottomWidth: 0,
            duration: 0.26,
            ease: "power2.inOut",
            onComplete: () => {
                removedRow.remove();
                finish();
            }
        });
        return;
    }

    // Phase 1: exit removedRow completely first so following rows NEVER overlap it
    gsap.to(removedRow, {
        opacity: 0,
        x: -28,
        scale: 0.98,
        duration: 0.2,
        ease: "power2.in",
        onComplete: () => {
            const followingRows = [...container.querySelectorAll("[data-cart-row]:not([data-removing='1'])")]
                .filter((row) => Boolean(removedRow.compareDocumentPosition(row) & Node.DOCUMENT_POSITION_FOLLOWING));

            if (followingRows.length === 0) {
                removedRow.remove();
                finish();
                return;
            }

            // 1. FIRST: record visual positions before collapsing layout
            const firstTops = followingRows.map((row) => row.getBoundingClientRect().top);
            followingRows.forEach((row) => {
                gsap.killTweensOf(row);
                gsap.set(row, { clearProps: "y" });
            });

            // 2. Remove the already-invisible row so layout collapses cleanly
            removedRow.remove();

            // 3. LAST + INVERT + PLAY: closer rows slide up faster and earlier
            let remaining = followingRows.length;
            followingRows.forEach((row, index) => {
                const lastTop = row.getBoundingClientRect().top;
                const deltaY = firstTops[index] - lastTop;
                const duration = Math.min(0.68, 0.26 + index * 0.085);
                const delay = index * 0.04;

                gsap.fromTo(
                    row,
                    { y: deltaY },
                    {
                        y: 0,
                        duration,
                        delay,
                        ease: "power3.out",
                        clearProps: "transform",
                        onComplete: () => {
                            remaining -= 1;
                            if (remaining === 0) finish();
                        }
                    }
                );
            });
        }
    });
}

function showToast(message, type) {
    if (!message) return;
    if (document.querySelector("dialog[open]")) return;

    const region = document.getElementById("toast-region");
    if (!region) return;

    const toast = document.createElement("div");
    toast.className = `toast-card${type === "error" ? " toast-card--error" : ""}`;
    toast.setAttribute("popover", "manual");

    const text = document.createElement("span");
    text.textContent = message;

    const closeBtn = document.createElement("button");
    closeBtn.type = "button";
    closeBtn.className = "toast-card__close";
    closeBtn.setAttribute("aria-label", "Đóng thông báo");
    closeBtn.textContent = "×";

    let dismissTimer;
    const closeToast = async () => {
        clearTimeout(dismissTimer);
        await closeTopLayer(toast, true);
        toast.remove();
    };

    closeBtn.addEventListener("click", closeToast);
    toast.addEventListener("focusin", () => clearTimeout(dismissTimer));
    toast.addEventListener("focusout", () => {
        dismissTimer = setTimeout(closeToast, 3500);
    });

    toast.append(text, closeBtn);
    region.appendChild(toast);
    toast.showPopover?.();

    if (typeof document.ariaNotify === "function") {
        document.ariaNotify(message);
    } else {
        const announcer = document.getElementById("a11y-announcer");
        if (announcer) announcer.textContent = message;
    }

    dismissTimer = setTimeout(closeToast, 4200);
}

function initSearchPalette() {
    const dialog = document.getElementById("search-palette");
    const input = document.getElementById("search-palette-input");
    const resultsEl = document.getElementById("search-palette-results");
    const statusEl = document.getElementById("search-palette-status");
    if (!dialog || !input || !resultsEl) return;

    let controller = null;
    let debounceTimer = null;
    let hasLoadedInitial = false;

    const renderResults = (items, query) => {
        resultsEl.replaceChildren();
        if (statusEl) {
            if (!query) {
                statusEl.textContent = items.length ? "Gợi ý nổi bật" : "Nhập tên sách hoặc tác giả để tìm";
            } else {
                statusEl.textContent = items.length
                    ? `Tìm thấy ${items.length} tựa sách phù hợp`
                    : `Không có sách khớp với “${query}”`;
            }
        }

        if (!items.length) {
            const empty = document.createElement("p");
            empty.className = "t-small muted";
            empty.textContent = "Thử nhập không dấu (ví dụ: nha gia kim) hoặc nhấn Enter để mở trang Cửa hàng.";
            resultsEl.appendChild(empty);
            return;
        }

        items.forEach((item) => {
            const link = document.createElement("a");
            link.className = "search-result-item";
            link.href = item.detailsUrl || `/Books/Details/${item.id}`;

            const thumb = document.createElement("div");
            thumb.className = "search-result-item__thumb";
            if (item.imagePath) {
                const img = document.createElement("img");
                img.src = item.imagePath;
                img.alt = "";
                img.width = 48;
                img.height = 68;
                img.loading = "lazy";
                thumb.appendChild(img);
            } else {
                thumb.textContent = "Sách";
            }

            const meta = document.createElement("div");
            meta.className = "search-result-item__meta";

            const title = document.createElement("strong");
            title.className = "search-result-item__title";
            title.textContent = item.title || "";

            const sub = document.createElement("span");
            sub.className = "t-small muted";
            const stockNote = item.stockQuantity > 0 ? `Còn ${item.stockQuantity}` : "Hết hàng";
            sub.textContent = `${item.author || ""} · ${item.categoryName || ""} · ${stockNote}`;

            meta.append(title, sub);

            const price = document.createElement("span");
            price.className = "search-result-item__price";
            price.textContent = item.priceFormatted || "";

            link.append(thumb, meta, price);
            link.addEventListener("click", () => {
                if (dialog.open) dialog.close("navigate");
            });
            resultsEl.appendChild(link);
        });
    };

    const fetchSuggestions = async (query) => {
        controller?.abort();
        controller = new AbortController();
        try {
            const res = await fetch(`/Books/Suggest?q=${encodeURIComponent(query)}`, {
                signal: controller.signal,
                headers: { Accept: "application/json" }
            });
            if (!res.ok) return;
            const data = await res.json();
            renderResults(Array.isArray(data.items) ? data.items : [], data.query || "");
        } catch (err) {
            if (err?.name !== "AbortError" && statusEl) {
                statusEl.textContent = "Không tải được gợi ý lúc này. Nhấn Enter để tìm trực tiếp.";
            }
        }
    };

    const openSearch = () => {
        const nav = document.querySelector(".nav.is-open");
        // Smooth Lenis + ScrollTrigger reveal for About page map frame
    const mapStage = document.querySelector("[data-map-stage]");
    if (mapStage) {
        gsap.fromTo(
            mapStage,
            { y: 24, scale: 0.975 },
            {
                y: 0,
                scale: 1,
                ease: "power2.out",
                scrollTrigger: {
                    trigger: mapStage,
                    start: "top 94%",
                    end: "top 66%",
                    scrub: tiltScrub,
                    invalidateOnRefresh: true
                }
            }
        );
    }

    if (nav) {
            nav.classList.remove("is-open");
            document.body.classList.remove("nav-locked");
        }
        if (!dialog.open) {
            dialog.removeAttribute("data-closing");
            dialog.showModal();
        }
        input.focus();
        input.select();
        if (!hasLoadedInitial) {
            hasLoadedInitial = true;
            fetchSuggestions(input.value.trim());
        }
    };

    document.addEventListener("click", (event) => {
        if (event.target.closest("[data-search-open]")) {
            event.preventDefault();
            openSearch();
        }
    });

    document.addEventListener("keydown", (event) => {
        const isCmdK = (event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "k";
        const target = event.target;
        const isTyping = target?.matches?.("input, textarea, select") || target?.isContentEditable;
        const isSlash = event.key === "/" && !event.ctrlKey && !event.metaKey && !event.altKey && !isTyping;
        if (isCmdK || isSlash) {
            event.preventDefault();
            openSearch();
        }
    });

    input.addEventListener("input", () => {
        clearTimeout(debounceTimer);
        debounceTimer = setTimeout(() => fetchSuggestions(input.value.trim()), 200);
    });

    resultsEl.addEventListener("keydown", (event) => {
        if (event.key !== "ArrowDown" && event.key !== "ArrowUp") return;
        const links = [...resultsEl.querySelectorAll("a.search-result-item")];
        if (!links.length) return;
        event.preventDefault();
        const idx = links.indexOf(document.activeElement);
        const next = event.key === "ArrowDown"
            ? links[(idx + 1) % links.length]
            : links[(idx - 1 + links.length) % links.length];
        next?.focus();
    });
}

function initCatalogFilters() {
    const page = document.getElementById("catalog-page");
    const drawer = document.getElementById("catalog-filter-drawer");
    if (drawer && window.matchMedia?.("(max-width: 1023px)")?.matches) {
        drawer.open = false;
    }

    if (!page) return;

    const form = page.querySelector("[data-filter-form]");
    const resultsEl = document.getElementById("catalog-results");
    const chipBarEl = document.getElementById("catalog-chip-bar");
    const countPillEl = document.getElementById("catalog-count-pill");
    const reducedMotion = window.matchMedia?.("(prefers-reduced-motion: reduce)")?.matches;
    let activeController = null;

    const buildFormUrl = () => {
        if (!form) return window.location.href;
        const base = new URL(form.getAttribute("action") || window.location.pathname, window.location.origin);
        const params = new URLSearchParams();
        for (const [key, rawValue] of new FormData(form).entries()) {
            const value = String(rawValue).trim();
            if (!value) continue;
            if (key === "Sort" && value === "newest") continue;
            params.set(key, value);
        }
        const qs = params.toString();
        return qs ? `${base.pathname}?${qs}` : base.pathname;
    };

    const syncSidebarFromDocument = (doc) => {
        if (!form) return;
        const nextForm = doc.querySelector("[data-filter-form]");
        if (!nextForm) return;

        const queryInput = form.querySelector("[name='Query']");
        const nextQuery = nextForm.querySelector("[name='Query']");
        if (queryInput && nextQuery && document.activeElement !== queryInput) {
            queryInput.value = nextQuery.value;
        }

        const catSelect = form.querySelector("[name='CategoryId']");
        const nextCat = nextForm.querySelector("[name='CategoryId']");
        if (catSelect && nextCat) {
            catSelect.value = nextCat.value;
        }

        const sortSelect = form.querySelector("[name='Sort']");
        const nextSort = nextForm.querySelector("[name='Sort']");
        if (sortSelect && nextSort) {
            sortSelect.value = nextSort.value;
        }

        const nextCheckedPrice = nextForm.querySelector("input[name='PriceRange']:checked")?.value ?? "";
        form.querySelectorAll("input[name='PriceRange']").forEach((radio) => {
            radio.checked = radio.value === nextCheckedPrice;
        });
    };

    const announceCatalogCount = (text) => {
        if (!text) return;
        if (typeof document.ariaNotify === "function") {
            document.ariaNotify(`Đang hiển thị ${text}`);
        } else {
            const announcer = document.getElementById("a11y-announcer");
            if (announcer) announcer.textContent = `Đang hiển thị ${text}`;
        }
    };

    const fetchAndSwapCatalog = async (url, { pushState = true, scrollToResults = false } = {}) => {
        if (!resultsEl) {
            window.location.assign(url);
            return;
        }

        activeController?.abort();
        activeController = new AbortController();
        resultsEl.classList.add("is-loading");
        resultsEl.setAttribute("aria-busy", "true");

        try {
            const response = await fetch(url, {
                signal: activeController.signal,
                headers: { "X-Requested-With": "XMLHttpRequest" }
            });
            if (!response.ok) {
                window.location.assign(url);
                return;
            }

            const html = await response.text();
            const doc = new DOMParser().parseFromString(html, "text/html");
            const nextResults = doc.getElementById("catalog-results");
            if (!nextResults) {
                window.location.assign(url);
                return;
            }

            window.__suppressNavRevealUntil = performance.now() + 400;
            resultsEl.innerHTML = nextResults.innerHTML;

            const nextChipBar = doc.getElementById("catalog-chip-bar");
            if (chipBarEl && nextChipBar) {
                chipBarEl.innerHTML = nextChipBar.innerHTML;
            }

            const nextCount = doc.getElementById("catalog-count-pill");
            if (countPillEl && nextCount) {
                countPillEl.textContent = nextCount.textContent;
                announceCatalogCount(nextCount.textContent?.trim() || "");
            }

            if (doc.title) {
                document.title = doc.title;
            }

            syncSidebarFromDocument(doc);

            if (pushState) {
                const resolvedUrl = new URL(url, window.location.origin);
                const nextHref = resolvedUrl.pathname + resolvedUrl.search;
                if (nextHref !== window.location.pathname + window.location.search) {
                    window.history.pushState({ catalogUrl: nextHref }, "", nextHref);
                }
            }

            // Only gently align results on pagination, or if results ended up scrolled completely out of view.
            const rect = resultsEl.getBoundingClientRect();
            const completelyAboveViewport = rect.bottom < 120;
            if (scrollToResults || completelyAboveViewport) {
                const navOffset = document.body.classList.contains("is-nav-tucked") ? 20 : 88;
                const targetY = Math.max(0, window.scrollY + rect.top - navOffset);
                if (window.mocLenis && !reducedMotion) {
                    window.mocLenis.scrollTo(targetY, { duration: 0.45 });
                } else {
                    window.scrollTo({ top: targetY, behavior: reducedMotion ? "auto" : "smooth" });
                }
            }

            window.mocRefreshReveals?.(resultsEl);
            window.ScrollTrigger?.refresh();
            if (window.scrollY < 220) {
                document.querySelector(".nav")?.classList.remove("nav--tucked");
                document.body.classList.remove("is-nav-tucked");
            }
        } catch (err) {
            if (err?.name !== "AbortError") {
                window.location.assign(url);
            }
        } finally {
            resultsEl.classList.remove("is-loading");
            resultsEl.removeAttribute("aria-busy");
        }
    };

    if (form) {
        form.addEventListener("submit", (event) => {
            event.preventDefault();
            fetchAndSwapCatalog(buildFormUrl(), { pushState: true, scrollToResults: false });
        });

        form.addEventListener("change", (event) => {
            const control = event.target;
            if (!control.matches?.("[data-auto-submit]")) return;
            fetchAndSwapCatalog(buildFormUrl(), { pushState: true, scrollToResults: false });
        });
    }

    page.addEventListener("click", (event) => {
        if (event.defaultPrevented || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
        const link = event.target.closest("a[data-catalog-link]");
        if (!link) return;
        const href = link.getAttribute("href");
        if (!href) return;
        event.preventDefault();
        fetchAndSwapCatalog(href, {
            pushState: true,
            scrollToResults: link.hasAttribute("data-catalog-page")
        });
    });

    window.addEventListener("popstate", () => {
        if (document.getElementById("catalog-page")) {
            fetchAndSwapCatalog(window.location.pathname + window.location.search, {
                pushState: false,
                scrollToResults: false
            });
        }
    });
}

// TasteSkill-inspired unified scroll-reveal engine (IntersectionObserver + MutationObserver, runs once)
function initScrollReveal() {
    window.__mocRevealBooted = true;
    document.documentElement.classList.add("reveal-ready");

    const observed = new WeakSet();
    const markRevealed = (el, autoStaggerIndex = null) => {
        if (el.hasAttribute("data-revealed")) return;
        if (autoStaggerIndex !== null && !el.style.getPropertyValue("--reveal-i")) {
            el.style.setProperty("--reveal-i", String(Math.min(autoStaggerIndex, 6)));
        }
        el.setAttribute("data-revealed", "");
        const idx = parseFloat(el.style.getPropertyValue("--reveal-i")) || 0;
        const doneDelay = Math.round(920 + idx * 70);
        setTimeout(() => {
            el.setAttribute("data-revealed-done", "");
        }, doneDelay);
    };

    if (!("IntersectionObserver" in window)) {
        document.querySelectorAll("[data-reveal]").forEach((el) => markRevealed(el));
        return;
    }

    const io = new IntersectionObserver(
        (entries) => {
            const entering = entries
                .filter((entry) => entry.isIntersecting)
                .sort((a, b) => {
                    const ra = a.boundingClientRect;
                    const rb = b.boundingClientRect;
                    if (Math.abs(ra.top - rb.top) > 24) return ra.top - rb.top;
                    return ra.left - rb.left;
                });

            entering.forEach((entry, idx) => {
                const el = entry.target;
                io.unobserve(el);
                markRevealed(el, idx);
            });
        },
        {
            rootMargin: "0px 0px -8% 0px",
            threshold: 0
        }
    );

    const registerAll = (root = document) => {
        const nodes = root.querySelectorAll ? root.querySelectorAll("[data-reveal]:not([data-revealed])") : [];
        const immediate = [];
        nodes.forEach((el) => {
            if (observed.has(el)) return;
            observed.add(el);
            const rect = el.getBoundingClientRect();
            // Already scrolled past or well inside the initial viewport -> reveal smoothly in order
            if (rect.height > 0 && rect.top < window.innerHeight * 0.92) {
                immediate.push(el);
            } else {
                io.observe(el);
            }
        });

        if (immediate.length) {
            immediate.sort((a, b) => {
                const ra = a.getBoundingClientRect();
                const rb = b.getBoundingClientRect();
                if (Math.abs(ra.top - rb.top) > 24) return ra.top - rb.top;
                return ra.left - rb.left;
            });
            requestAnimationFrame(() => {
                immediate.forEach((el, idx) => markRevealed(el, idx));
            });
        }
    };

    window.mocRefreshReveals = registerAll;
    registerAll(document);

    const mo = new MutationObserver((mutations) => {
        for (const m of mutations) {
            m.addedNodes.forEach((node) => {
                if (node.nodeType !== 1) return;
                if (node.matches?.("[data-reveal]:not([data-revealed])")) {
                    registerAll(node.parentElement || document);
                } else if (node.querySelector?.("[data-reveal]:not([data-revealed])")) {
                    registerAll(node);
                }
            });
        }
    });
    mo.observe(document.body, { childList: true, subtree: true });
}

function initStorefrontMotion() {
    const reducedMotion = window.matchMedia?.("(prefers-reduced-motion: reduce)")?.matches;
    if (reducedMotion || typeof window.gsap === "undefined" || typeof window.ScrollTrigger === "undefined") {
        return;
    }

    const gsap = window.gsap;
    const ScrollTrigger = window.ScrollTrigger;
    const nav = document.querySelector(".nav");
    const tiltScrub = window.mocLenis ? true : 0.5;
    const isNarrowViewport = window.matchMedia?.("(max-width: 767px)")?.matches;

    // Deep 3D scroll-unfold tilt ONLY on the photo inside Section 2 (#curated) showcase card
    const curatedTiltPhoto = document.querySelector("[data-tilt3d='curated']");
    if (curatedTiltPhoto) {
        gsap.fromTo(
            curatedTiltPhoto,
            { y: 42, rotationX: 44, rotationY: -10, rotation: 0, skewX: 0, scale: 0.82 },
            {
                y: 0,
                rotationX: 0,
                rotationY: 0,
                rotation: 0,
                skewX: 0,
                scale: 1,
                ease: "none",
                scrollTrigger: {
                    trigger: curatedTiltPhoto.closest("#curated") || curatedTiltPhoto,
                    start: "top 95%",
                    end: "top -4%",
                    scrub: tiltScrub,
                    invalidateOnRefresh: true
                }
            }
        );
    }

    // Deep 3D scroll-unfold tilt ONLY on the photo inside #latest showcase card
    const latestTiltPhoto = document.querySelector("[data-tilt3d='latest']");
    if (latestTiltPhoto) {
        gsap.fromTo(
            latestTiltPhoto,
            isNarrowViewport
                ? { y: 24, rotationX: 26, rotationY: 0, rotation: 0, skewX: 0, scale: 0.9 }
                : { y: 42, rotationX: 44, rotationY: 10, rotation: 0, skewX: 0, scale: 0.82 },
            {
                y: 0,
                rotationX: 0,
                rotationY: 0,
                rotation: 0,
                skewX: 0,
                scale: 1,
                ease: "none",
                scrollTrigger: {
                    trigger: latestTiltPhoto.closest("#latest") || latestTiltPhoto,
                    start: "top 95%",
                    end: "center 48%",
                    scrub: tiltScrub,
                    invalidateOnRefresh: true
                }
            }
        );
    }

    // Smooth Lenis + ScrollTrigger reveal for About page map frame
    const mapStage = document.querySelector("[data-map-stage]");
    if (mapStage) {
        gsap.fromTo(
            mapStage,
            { y: 24, scale: 0.975 },
            {
                y: 0,
                scale: 1,
                ease: "power2.out",
                scrollTrigger: {
                    trigger: mapStage,
                    start: "top 94%",
                    end: "top 66%",
                    scrub: tiltScrub,
                    invalidateOnRefresh: true
                }
            }
        );
    }

    if (nav) {
        let lastScrollY = window.scrollY;
        ScrollTrigger.create({
            start: 0,
            end: "max",
            onUpdate: (self) => {
                if (ScrollTrigger.isRefreshing || performance.now() < (window.__suppressNavRevealUntil || 0)) {
                    lastScrollY = self.scroll();
                    return;
                }
                const y = self.scroll();
                const delta = y - lastScrollY;
                lastScrollY = y;
                nav.classList.toggle("nav--scrolled", y > 24);
                const keepVisible = y < 220
                    || performance.now() < (window.__keepNavRevealedUntil || 0)
                    || nav.classList.contains("is-open")
                    || nav.matches(":focus-within")
                    || !!document.querySelector("dialog[open]");
                if (keepVisible) {
                    nav.classList.remove("nav--tucked");
                    document.body.classList.remove("is-nav-tucked");
                    return;
                }
                if (Math.abs(delta) < 3) {
                    return;
                }
                const isTucked = delta > 0;
                nav.classList.toggle("nav--tucked", isTucked);
                document.body.classList.toggle("is-nav-tucked", isTucked);
            }
        });
    }

    const promise = document.getElementById("promise");
    if (promise) {
        let bloom = document.querySelector(".promise-dark-bloom");
        if (!bloom) {
            bloom = document.createElement("div");
            bloom.className = "promise-dark-bloom";
            bloom.setAttribute("aria-hidden", "true");
            bloom.innerHTML = `<div class="promise-dark-bloom__orb"></div>`;
            document.body.prepend(bloom);
        }
        const orb = bloom.querySelector(".promise-dark-bloom__orb");
        document.body.classList.add("has-promise-bloom");

        // Solid core ends at 64% of 320px base radius -> ensure full viewport coverage at progress = 1
        const getMaxScale = () => (Math.hypot(window.innerWidth * 0.5, window.innerHeight) + 120) / (320 * 0.64);
        const bloomState = { progress: 0 };
        const applyBloom = () => {
            const p = Math.max(0, Math.min(1, bloomState.progress));
            if (orb) {
                const scale = p <= 0.001 ? 0 : 0.08 + p * getMaxScale();
                const opacity = p <= 0.001 ? 0 : Math.min(1, p * 4.5);
                orb.style.transform = `scale(${scale.toFixed(4)})`;
                orb.style.opacity = opacity.toFixed(3);
            }
            document.body.classList.toggle("is-promise-dark", p >= 0.42);
        };

        gsap.to(bloomState, {
            progress: 1,
            ease: "none",
            onUpdate: applyBloom,
            scrollTrigger: {
                trigger: promise,
                start: "top 68%",
                end: "top 6%",
                scrub: tiltScrub,
                invalidateOnRefresh: true,
                onRefresh: (self) => {
                    bloomState.progress = self.progress;
                    applyBloom();
                }
            }
        });
    }

    const sunrise = document.querySelector(".foot-sunrise");
    if (sunrise) {
        const glow = sunrise.querySelector(".fs-glow");
        const chars = sunrise.querySelectorAll(".fs-word .fs-ch");
        const tl = gsap.timeline({
            scrollTrigger: {
                trigger: sunrise,
                start: "top 95%",
                end: "max",
                scrub: 0.55
            }
        });
        if (glow) {
            tl.fromTo(
                glow,
                { yPercent: 24, scaleX: 0.72, scaleY: 0.42, opacity: 0.35 },
                { yPercent: 0, scaleX: 1, scaleY: 1, opacity: 1, ease: "none" },
                0
            );
        }
        if (chars.length) {
            tl.fromTo(
                chars,
                { yPercent: 115 },
                {
                    yPercent: 28,
                    ease: "power2.out",
                    stagger: { each: 0.045, from: "center" }
                },
                0.04
            );
        }
    }
}
