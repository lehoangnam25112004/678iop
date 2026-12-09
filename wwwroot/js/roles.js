document.addEventListener("DOMContentLoaded", () => {
    const root = document.getElementById("role-management");
    if (!root) {
        return;
    }

    const searchForm = document.getElementById("role-search-form");
    const searchInput = document.getElementById("role-search");
    const tableContainer = document.getElementById("role-table-container");
    const modalPlaceholder = document.getElementById("modal-placeholder");
    const message = document.getElementById("role-operation-message");
    let currentPage = Number(tableContainer.querySelector("[data-current-page]")?.dataset.currentPage || 1);

    function showMessage(text, isError) {
        message.textContent = text;
        message.classList.remove("d-none", "alert-success", "alert-danger");
        message.classList.add(isError ? "alert-danger" : "alert-success");
    }

    function clearMessage() {
        message.classList.add("d-none");
        message.textContent = "";
    }

    async function loadTable(page) {
        const url = new URL(root.dataset.tableUrl, window.location.origin);
        url.searchParams.set("searchTerm", searchInput.value.trim());
        url.searchParams.set("page", String(page));

        const response = await fetch(url, {
            headers: { "X-Requested-With": "XMLHttpRequest" }
        });
        if (!response.ok) {
            throw new Error("Không thể tải danh sách vai trò.");
        }

        tableContainer.innerHTML = await response.text();
        const pageElement = tableContainer.querySelector("[data-current-page]");
        currentPage = Number(pageElement?.dataset.currentPage || 1);
    }

    async function openModal(url) {
        clearMessage();
        const response = await fetch(url, {
            headers: { "X-Requested-With": "XMLHttpRequest" }
        });
        if (!response.ok) {
            throw new Error("Không thể tải hộp thoại vai trò.");
        }

        modalPlaceholder.innerHTML = await response.text();
        const modalElement = modalPlaceholder.querySelector(".modal");
        if (!modalElement) {
            modalPlaceholder.replaceChildren();
            throw new Error("Nội dung hộp thoại không hợp lệ.");
        }

        modalElement.addEventListener("hidden.bs.modal", () => {
            if (modalPlaceholder.contains(modalElement)) {
                modalPlaceholder.replaceChildren();
            }
        }, { once: true });

        const form = modalElement.querySelector("form");
        if (form) {
            if (window.jQuery?.validator?.unobtrusive) {
                window.jQuery.validator.unobtrusive.parse(form);
            }
            form.addEventListener("submit", submitForm);
        }

        bootstrap.Modal.getOrCreateInstance(modalElement).show();
    }

    function showValidationErrors(form, errors) {
        const summary = form.querySelector("[data-valmsg-summary='true']");
        if (summary) {
            summary.replaceChildren();
        }
        form.querySelectorAll("[data-valmsg-for]").forEach((element) => {
            element.textContent = "";
            element.classList.remove("field-validation-error");
            element.classList.add("field-validation-valid");
        });

        for (const [field, messages] of Object.entries(errors || {})) {
            const text = messages.join(" ");
            if (!field && summary) {
                const list = document.createElement("ul");
                const item = document.createElement("li");
                item.textContent = text;
                list.appendChild(item);
                summary.appendChild(list);
                continue;
            }

            const validationMessage = Array.from(form.querySelectorAll("[data-valmsg-for]"))
                .find((element) => element.dataset.valmsgFor.toLowerCase() === field.toLowerCase());
            if (validationMessage) {
                validationMessage.textContent = text;
                validationMessage.classList.remove("field-validation-valid");
                validationMessage.classList.add("field-validation-error");
            } else if (summary) {
                const list = summary.querySelector("ul") || document.createElement("ul");
                const item = document.createElement("li");
                item.textContent = text;
                list.appendChild(item);
                if (!list.parentElement) {
                    summary.appendChild(list);
                }
            }
        }
    }

    async function submitForm(event) {
        event.preventDefault();
        const form = event.currentTarget;
        if (window.jQuery?.validator && !window.jQuery(form).valid()) {
            return;
        }

        const submitButton = form.querySelector("button[type='submit']");
        if (submitButton) {
            submitButton.disabled = true;
        }

        try {
            const response = await fetch(form.action, {
                method: "POST",
                body: new FormData(form),
                headers: { "X-Requested-With": "XMLHttpRequest" }
            });
            const responseText = await response.text();
            let result;
            try {
                result = responseText ? JSON.parse(responseText) : {};
            } catch {
                throw new Error("Máy chủ trả về phản hồi không hợp lệ.");
            }

            if (!response.ok) {
                if (response.status === 400 && result.errors) {
                    showValidationErrors(form, result.errors);
                }
                throw new Error(result.message || "Không thể hoàn tất thao tác.");
            }

            bootstrap.Modal.getInstance(form.closest(".modal"))?.hide();
            showMessage(result.message || "Đã cập nhật vai trò.", false);
            await loadTable(currentPage);
        } catch (error) {
            showMessage(error.message || "Đã xảy ra lỗi khi thao tác vai trò.", true);
        } finally {
            if (submitButton) {
                submitButton.disabled = false;
            }
        }
    }

    searchForm.addEventListener("submit", async (event) => {
        event.preventDefault();
        clearMessage();
        try {
            await loadTable(1);
        } catch (error) {
            showMessage(error.message, true);
        }
    });

    tableContainer.addEventListener("click", async (event) => {
        const target = event.target instanceof Element ? event.target.closest("a") : null;
        if (!target) {
            return;
        }

        const pageItem = target.closest(".page-item");
        if (pageItem?.classList.contains("disabled")) {
            event.preventDefault();
            return;
        }
        if (target.hasAttribute("data-page")) {
            event.preventDefault();
            clearMessage();
            try {
                await loadTable(Number(target.dataset.page));
            } catch (error) {
                showMessage(error.message, true);
            }
            return;
        }

        if (target.dataset.modalUrl) {
            event.preventDefault();
            try {
                await openModal(target.dataset.modalUrl);
            } catch (error) {
                showMessage(error.message, true);
            }
        }
    });

    root.addEventListener("click", async (event) => {
        const target = event.target instanceof Element
            ? event.target.closest("[data-modal-url]")
            : null;
        if (!target || tableContainer.contains(target)) {
            return;
        }

        try {
            await openModal(target.dataset.modalUrl);
        } catch (error) {
            showMessage(error.message, true);
        }
    });
});
