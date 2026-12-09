document.addEventListener("DOMContentLoaded", () => {
    const root = document.querySelector("[data-management]");
    if (!root) return;

    const prefix = root.dataset.management;
    const label = root.dataset.entityLabel;
    const searchForm = document.getElementById(`${prefix}-search-form`);
    const searchInput = document.getElementById(`${prefix}-search`);
    const filter = document.getElementById(root.dataset.filterId);
    const tableContainer = document.getElementById(`${prefix}-table-container`);
    const modalPlaceholder = document.getElementById("modal-placeholder");
    const message = document.getElementById(`${prefix}-operation-message`);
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
        url.searchParams.set(root.dataset.filterName, filter.value);
        url.searchParams.set("page", String(page));
        const response = await fetch(url, { headers: { "X-Requested-With": "XMLHttpRequest" } });
        if (!response.ok) throw new Error(`Không thể tải danh sách ${label}.`);
        tableContainer.innerHTML = await response.text();
        currentPage = Number(tableContainer.querySelector("[data-current-page]")?.dataset.currentPage || 1);
    }

    function showValidationErrors(form, errors) {
        const summary = form.querySelector("[data-valmsg-summary='true']");
        if (summary) summary.replaceChildren();
        form.querySelectorAll("[data-valmsg-for]").forEach((element) => {
            element.textContent = "";
            element.classList.remove("field-validation-error");
            element.classList.add("field-validation-valid");
        });
        for (const [field, messages] of Object.entries(errors || {})) {
            const target = Array.from(form.querySelectorAll("[data-valmsg-for]"))
                .find((element) => element.dataset.valmsgFor.toLowerCase() === field.toLowerCase());
            if (target) {
                target.textContent = messages.join(" ");
                target.classList.remove("field-validation-valid");
                target.classList.add("field-validation-error");
            } else if (summary) {
                const list = summary.querySelector("ul") || document.createElement("ul");
                const item = document.createElement("li");
                item.textContent = messages.join(" ");
                list.appendChild(item);
                if (!list.parentElement) summary.appendChild(list);
            }
        }
    }

    async function openModal(url) {
        clearMessage();
        const response = await fetch(url, { headers: { "X-Requested-With": "XMLHttpRequest" } });
        if (!response.ok) throw new Error(response.status === 403
            ? "Bạn không có quyền thực hiện thao tác này."
            : `Không thể tải hộp thoại ${label}.`);
        modalPlaceholder.innerHTML = await response.text();
        const modalElement = modalPlaceholder.querySelector(".modal");
        if (!modalElement) {
            modalPlaceholder.replaceChildren();
            throw new Error("Nội dung hộp thoại không hợp lệ.");
        }
        modalElement.addEventListener("hidden.bs.modal", () => {
            if (modalPlaceholder.contains(modalElement)) modalPlaceholder.replaceChildren();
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

    async function submitForm(event) {
        event.preventDefault();
        const form = event.currentTarget;
        if (window.jQuery?.validator && !window.jQuery(form).valid()) return;

        const loanDate = form.elements.namedItem("LoanDate")?.value;
        const dueDate = form.elements.namedItem("DueDate")?.value;
        if (loanDate && dueDate && dueDate < loanDate) {
            showValidationErrors(form, { DueDate: ["Hạn trả không được trước ngày mượn."] });
            return;
        }

        const button = form.querySelector("button[type='submit']");
        if (button) button.disabled = true;
        try {
            const response = await fetch(form.action, {
                method: "POST",
                body: new FormData(form),
                headers: { "X-Requested-With": "XMLHttpRequest" }
            });
            if (response.status === 403) throw new Error("Bạn không có quyền thực hiện thao tác này.");
            const contentType = response.headers.get("content-type") || "";
            if (!contentType.includes("application/json")) throw new Error("Máy chủ trả về phản hồi không hợp lệ.");
            const result = await response.json();
            if (!response.ok) {
                showValidationErrors(form, result.errors || { "": [result.message || "Không thể hoàn tất thao tác."] });
                return;
            }
            bootstrap.Modal.getInstance(form.closest(".modal"))?.hide();
            showMessage(result.message, false);
            await loadTable(currentPage);
        } catch (error) {
            showValidationErrors(form, { "": [error.message || `Đã xảy ra lỗi khi thao tác ${label}.`] });
            showMessage(error.message || `Đã xảy ra lỗi khi thao tác ${label}.`, true);
        } finally {
            if (button) button.disabled = false;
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
        if (!target) return;
        if (target.closest(".page-item")?.classList.contains("disabled")) {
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
        } else if (target.dataset.modalUrl) {
            event.preventDefault();
            try {
                await openModal(target.dataset.modalUrl);
            } catch (error) {
                showMessage(error.message, true);
            }
        }
    });

    root.addEventListener("click", async (event) => {
        const target = event.target instanceof Element ? event.target.closest("[data-modal-url]") : null;
        if (!target || tableContainer.contains(target)) return;
        event.preventDefault();
        try {
            await openModal(target.dataset.modalUrl);
        } catch (error) {
            showMessage(error.message, true);
        }
    });
});
