(() => {
  "use strict";

  const storageKey = "prj03.library.session";
  const pageSize = 10;
  const viewTitles = {
    catalog: "Danh mục sách",
    categories: "Quản lý thể loại",
    loans: "Mượn / trả",
    stats: "Thống kê",
    history: "Lịch sử của tôi"
  };
  const state = {
    token: "",
    user: null,
    page: 1,
    totalCount: 0,
    busy: false,
    currentView: "catalog",
    categoryOptions: null,
    members: null
  };

  const byId = (id) => document.getElementById(id);
  const toastRegion = byId("toastRegion");
  const loginForm = byId("loginForm");

  class ApiError extends Error {
    constructor(status, message) {
      super(message);
      this.status = status;
    }
  }

  function setBusy(control, busy) {
    if (!control) return;
    control.disabled = busy;
    control.setAttribute("aria-busy", String(busy));
  }

  function notify(message, kind = "success") {
    const toast = document.createElement("div");
    toast.className = `toast${kind === "error" ? " error" : ""}`;
    toast.setAttribute("role", kind === "error" ? "alert" : "status");
    toast.textContent = message;
    toastRegion.append(toast);
    window.setTimeout(() => toast.remove(), 5000);
  }

  function clearSession() {
    state.token = "";
    state.user = null;
    state.categoryOptions = null;
    state.members = null;
    sessionStorage.removeItem(storageKey);
    byId("appSection").hidden = true;
    byId("loginSection").hidden = false;
    byId("password").value = "";
  }

  async function api(path, options = {}) {
    const headers = new Headers(options.headers || {});
    if (options.body !== undefined && !headers.has("Content-Type")) {
      headers.set("Content-Type", "application/json");
    }
    if (state.token) headers.set("Authorization", `Bearer ${state.token}`);

    let response;
    try {
      response = await fetch(path, { ...options, headers });
    } catch {
      throw new ApiError(0, "Không kết nối được API. Kiểm tra Backend đang chạy rồi thử lại.");
    }

    const raw = await response.text();
    let body = null;
    if (raw) {
      try {
        body = JSON.parse(raw);
      } catch {
        body = raw;
      }
    }

    if (!response.ok) {
      let message = `Yêu cầu thất bại (HTTP ${response.status}).`;
      if (typeof body === "object" && body !== null) {
        const validationErrors = body.errors && typeof body.errors === "object"
          ? Object.values(body.errors).flat().filter(Boolean).join(" ")
          : "";
        message = body.message || validationErrors || body.title || message;
      } else if (body) {
        message = body;
      }
      throw new ApiError(response.status, message);
    }
    return body;
  }

  function handleError(error) {
    if (error instanceof ApiError && error.status === 401) {
      clearSession();
      notify("Phiên đăng nhập hết hạn hoặc token không hợp lệ. Vui lòng đăng nhập lại.", "error");
      return;
    }
    if (error instanceof ApiError && error.status === 403) {
      notify("Tài khoản hiện tại không có quyền thực hiện thao tác này (403).", "error");
      return;
    }
    notify(error.message || "Đã xảy ra lỗi không xác định.", "error");
  }

  function makeElement(tag, className, text) {
    const element = document.createElement(tag);
    if (className) element.className = className;
    if (text !== undefined && text !== null) element.textContent = String(text);
    return element;
  }

  function actionButton(label, className, action, id, title = label) {
    const button = makeElement("button", `text-button ${className || ""}`, label);
    button.type = "button";
    button.dataset.action = action;
    button.dataset.id = String(id);
    button.title = title;
    return button;
  }

  function formatDate(value) {
    if (!value) return "—";
    const date = new Date(value);
    if (Number.isNaN(date.getTime())) return "—";
    return new Intl.DateTimeFormat("vi-VN", {
      day: "2-digit",
      month: "2-digit",
      year: "numeric"
    }).format(date);
  }

  function showApplication(user) {
    state.user = user;
    state.token = user.token;
    sessionStorage.setItem(storageKey, JSON.stringify(user));
    byId("loginSection").hidden = true;
    byId("appSection").hidden = false;
    byId("identity").textContent = user.fullName || user.username;
    byId("roleLabel").textContent = user.role;
    byId("userAvatar").textContent = (user.fullName || user.username || "U")
      .trim()
      .charAt(0)
      .toLocaleUpperCase("vi");

    const isLibrarian = user.role === "Librarian";
    document.querySelectorAll(".librarian-only").forEach((element) => {
      element.hidden = !isLibrarian;
    });
    byId("bookFormPanel").hidden = true;
    document.querySelectorAll(".member-only").forEach((element) => {
      element.hidden = isLibrarian;
    });
    navigateTo("catalog");
  }

  async function restoreSession() {
    const rawSession = sessionStorage.getItem(storageKey);
    if (!rawSession) return;
    try {
      const saved = JSON.parse(rawSession);
      if (!saved.token || !["Librarian", "Member"].includes(saved.role)) {
        clearSession();
        return;
      }
      state.token = saved.token;
      await api("/api/books?page=1&pageSize=1");
      showApplication(saved);
    } catch (error) {
      handleError(error);
    }
  }

  async function navigateTo(viewName) {
    if (!viewTitles[viewName]) return;
    const isLibrarian = state.user?.role === "Librarian";
    const isMember = state.user?.role === "Member";
    if ((!isLibrarian && ["categories", "loans", "stats"].includes(viewName)) ||
        (!isMember && viewName === "history")) {
      notify("Bạn không có quyền mở chức năng này.", "error");
      return;
    }

    state.currentView = viewName;
    document.querySelectorAll(".view").forEach((view) => {
      view.hidden = view.id !== `${viewName}View`;
    });
    document.querySelectorAll("[data-view-link]").forEach((link) => {
      link.classList.toggle("active", link.dataset.viewLink === viewName);
    });
    byId("pageTitle").textContent = viewTitles[viewName];
    byId("sidebar").classList.remove("open");
    if (viewName === "catalog") await loadBooks(true);
    if (viewName === "categories") loadCategories();
    if (viewName === "loans") {
      await Promise.all([loadLoans(), loadBorrowBookOptions(), loadMembers()]);
    }
    if (viewName === "stats") loadStats();
    if (viewName === "history") loadHistory();
  }

  function makeQuery() {
    const query = new URLSearchParams({
      page: String(state.page),
      pageSize: String(pageSize)
    });
    const keyword = byId("keyword").value.trim();
    const categoryId = byId("categoryFilter").value.trim();
    const availability = byId("availability").value;
    if (keyword) query.set("keyword", keyword);
    if (categoryId) query.set("categoryId", categoryId);
    if (availability) query.set("availability", availability);
    return query;
  }

  async function loadBooks(refreshCategoryOptions = false) {
    try {
      await loadCategoryOptions(refreshCategoryOptions);
    } catch (error) {
      handleError(error);
      if (error instanceof ApiError && error.status === 401) return;
    }

    try {
      const data = await api(`/api/books?${makeQuery()}`);
      renderBooks(data);
    } catch (error) {
      handleError(error);
    }
  }

  function renderBooks(data) {
    const table = byId("booksTable");
    table.replaceChildren();
    const items = Array.isArray(data?.items) ? data.items : [];
    state.totalCount = Number(data?.totalCount || 0);
    byId("bookCount").textContent = `${state.totalCount} đầu sách`;
    byId("booksEmpty").hidden = items.length > 0;
    byId("paginationInfo").textContent =
      `Trang ${data?.page || state.page} · ${items.length} kết quả`;
    byId("previousPage").disabled = state.page <= 1;
    byId("nextPage").disabled = state.page * pageSize >= state.totalCount;

    for (const book of items) {
      const row = document.createElement("tr");
      const bookCell = document.createElement("td");
      bookCell.append(
        makeElement("span", "book-title", book.title),
        makeElement("span", "book-author", `${book.author} · Mã sách ${book.id}`)
      );
      const categoryCell = makeElement("td", "", book.categoryName);
      const stockCell = document.createElement("td");
      stockCell.append(makeElement(
        "span",
        `availability${book.availableCopies === 0 ? " unavailable" : ""}`,
        book.availableCopies > 0
          ? `Còn ${book.availableCopies}/${book.totalCopies} bản`
          : "Đã hết"
      ));
      row.append(bookCell, categoryCell, stockCell);

      if (state.user.role === "Librarian") {
        const actionsCell = document.createElement("td");
        const actions = makeElement("div", "row-actions");
        actions.append(
          actionButton("Ghi mượn", "", "start-borrow", book.id),
          actionButton("Sửa", "", "edit-book", book.id),
          actionButton("Xóa", "danger", "delete-book", book.id)
        );
        actionsCell.append(actions);
        row.append(actionsCell);
      }
      table.append(row);
    }
  }

  function resetBookForm() {
    byId("bookForm").reset();
    byId("bookId").value = "";
    byId("bookFormTitle").textContent = "Thêm đầu sách";
    byId("saveBookButton").textContent = "Lưu sách";
    byId("bookFormPanel").hidden = true;
  }

  async function showBookForm(book = null) {
    try {
      await loadCategoryOptions();
    } catch (error) {
      handleError(error);
      return;
    }
    byId("bookFormPanel").hidden = false;
    byId("bookFormTitle").textContent = book ? "Cập nhật đầu sách" : "Thêm đầu sách";
    byId("saveBookButton").textContent = book ? "Lưu thay đổi" : "Lưu sách";
    byId("bookId").value = book?.id || "";
    byId("bookTitle").value = book?.title || "";
    byId("bookAuthor").value = book?.author || "";
    byId("bookTotalCopies").value = book?.totalCopies ?? "";
    byId("bookCategoryId").value = book?.categoryId ?? "";
    byId("bookFormPanel").scrollIntoView({ behavior: "smooth", block: "center" });
    byId("bookTitle").focus();
  }

  async function submitBook(event) {
    event.preventDefault();
    const id = byId("bookId").value;
    const request = {
      title: byId("bookTitle").value.trim(),
      author: byId("bookAuthor").value.trim(),
      totalCopies: Number(byId("bookTotalCopies").value),
      categoryId: Number(byId("bookCategoryId").value)
    };
    if (!request.title || !request.author ||
        !Number.isInteger(request.totalCopies) || request.totalCopies < 1 ||
        !Number.isInteger(request.categoryId) || request.categoryId < 1) {
      notify("Vui lòng nhập đầy đủ thông tin sách hợp lệ.", "error");
      return;
    }

    const button = byId("saveBookButton");
    setBusy(button, true);
    try {
      await api(id ? `/api/books/${id}` : "/api/books", {
        method: id ? "PUT" : "POST",
        body: JSON.stringify(request)
      });
      resetBookForm();
      notify(id ? "Đã cập nhật sách." : "Đã thêm sách.");
      await loadBooks();
    } catch (error) {
      handleError(error);
    } finally {
      setBusy(button, false);
    }
  }

  async function handleBookAction(event) {
    const button = event.target.closest("[data-action]");
    if (!button) return;
    const bookId = Number(button.dataset.id);
    const action = button.dataset.action;
    try {
      if (action === "start-borrow") {
        await navigateTo("loans");
        const bookOption = [...byId("borrowBookId").options]
          .find((option) => option.value === String(bookId));
        if (bookOption) {
          byId("borrowBookId").value = String(bookId);
        } else {
          notify("Sách này hiện không còn bản khả dụng để mượn.", "error");
        }
        byId("borrowMemberId").focus();
      } else if (action === "edit-book") {
        const book = await api(`/api/books/${bookId}`);
        showBookForm(book);
      } else if (action === "delete-book" &&
                 window.confirm("Xóa đầu sách này? Sách đã có lượt mượn sẽ không xóa được.")) {
        await api(`/api/books/${bookId}`, { method: "DELETE" });
        notify("Đã xóa đầu sách.");
        await loadBooks();
      }
    } catch (error) {
      handleError(error);
    }
  }

  async function loadCategories() {
    try {
      const categories = await api("/api/categories");
      state.categoryOptions = normalizeCategoryOptions(categories);
      renderCategoryOptions();
      renderCategories(categories);
    } catch (error) {
      state.categoryOptions = null;
      renderCategoryOptionsError(error);
      handleError(error);
    }
  }

  function normalizeCategoryOptions(categories) {
    if (!Array.isArray(categories)) {
      throw new Error("API trả về danh sách thể loại không hợp lệ.");
    }
    return categories.map((category) => {
      if (!Number.isInteger(category.id) || category.id < 1 ||
          typeof category.name !== "string" || !category.name.trim()) {
        throw new Error("API trả về thể loại thiếu ID hoặc tên.");
      }
      return { id: category.id, name: category.name };
    });
  }

  async function loadCategoryOptions(forceRefresh = false) {
    if (state.categoryOptions && !forceRefresh) {
      renderCategoryOptions();
      return;
    }

    renderCategoryOptionsLoading();
    try {
      if (state.user.role === "Librarian") {
        state.categoryOptions = normalizeCategoryOptions(await api("/api/categories"));
      } else {
        const books = await loadAllBooks();
        const categories = new Map();
        for (const book of books) {
          categories.set(book.categoryId, book.categoryName);
        }
        state.categoryOptions = normalizeCategoryOptions(
          [...categories].map(([id, name]) => ({ id, name }))
        );
      }
      renderCategoryOptions();
    } catch (error) {
      state.categoryOptions = null;
      renderCategoryOptionsError(error);
      throw error;
    }
  }

  function renderCategoryOptionsLoading() {
    const filter = byId("categoryFilter");
    const bookCategory = byId("bookCategoryId");
    filter.disabled = true;
    bookCategory.disabled = true;
    byId("categoryFilterStatus").textContent = "Đang tải thể loại...";
    byId("bookCategoryStatus").textContent = "Đang tải thể loại...";
  }

  function renderCategoryOptionsError(error) {
    const filter = byId("categoryFilter");
    const bookCategory = byId("bookCategoryId");
    filter.disabled = false;
    bookCategory.disabled = true;
    filter.replaceChildren(new Option("Tất cả thể loại", ""));
    bookCategory.replaceChildren(new Option("Không tải được thể loại", ""));
    const message = error.message || "Không thể tải danh sách thể loại.";
    byId("categoryFilterStatus").textContent =
      `Không tải được danh sách thể loại. ${message}`;
    byId("bookCategoryStatus").textContent =
      "Không thể chọn thể loại khi danh sách chưa tải được.";
  }

  function renderCategoryOptions() {
    const filter = byId("categoryFilter");
    const bookCategory = byId("bookCategoryId");
    const selectedFilter = filter.value;
    const selectedBookCategory = bookCategory.value;
    const categories = state.categoryOptions || [];
    filter.disabled = false;
    bookCategory.disabled = categories.length === 0;
    filter.replaceChildren(new Option("Tất cả thể loại", ""));
    bookCategory.replaceChildren(new Option(
      categories.length ? "Chọn thể loại" : "Chưa có thể loại",
      ""
    ));
    for (const category of categories) {
      filter.add(new Option(category.name, String(category.id)));
      bookCategory.add(new Option(category.name, String(category.id)));
    }
    if (categories.some((category) => String(category.id) === selectedFilter)) {
      filter.value = selectedFilter;
    }
    if (categories.some((category) => String(category.id) === selectedBookCategory)) {
      bookCategory.value = selectedBookCategory;
    }
    byId("categoryFilterStatus").textContent = categories.length
      ? `${categories.length} thể loại đã tải.`
      : "Chưa có thể loại nào.";
    byId("bookCategoryStatus").textContent = categories.length
      ? ""
      : "Hãy tạo thể loại trước khi thêm sách.";
  }

  async function loadAllBooks(filters = {}) {
    const items = [];
    let page = 1;
    let totalCount = 0;
    do {
      const query = new URLSearchParams({
        page: String(page),
        pageSize: "100",
        ...filters
      });
      const response = await api(`/api/books?${query}`);
      if (!Array.isArray(response?.items) ||
          !Number.isInteger(response.totalCount) ||
          response.totalCount < 0) {
        throw new Error("API trả về danh sách sách không hợp lệ.");
      }
      const pageItems = response.items;
      items.push(...pageItems);
      totalCount = response.totalCount;
      if (!pageItems.length && items.length < totalCount) {
        throw new Error("Không thể tải đầy đủ danh sách sách từ API.");
      }
      page++;
    } while (items.length < totalCount);
    return items;
  }

  function renderCategories(categories) {
    const table = byId("categoriesTable");
    table.replaceChildren();
    const items = Array.isArray(categories) ? categories : [];
    byId("categoryCount").textContent = `${items.length} thể loại`;
    byId("categoriesEmpty").hidden = items.length > 0;
    for (const category of items) {
      const row = document.createElement("tr");
      const actions = makeElement("div", "row-actions");
      actions.append(
        actionButton("Sửa", "", "edit-category", category.id),
        actionButton("Xóa", "danger", "delete-category", category.id)
      );
      row.append(
        makeElement("td", "", category.id),
        makeElement("td", "", category.name)
      );
      const actionsCell = document.createElement("td");
      actionsCell.append(actions);
      row.append(actionsCell);
      table.append(row);
    }
  }

  async function submitCategory(event) {
    event.preventDefault();
    const id = byId("categoryId").value;
    const name = byId("categoryName").value.trim();
    if (!name || name.length > 200) {
      notify("Tên thể loại bắt buộc và tối đa 200 ký tự.", "error");
      return;
    }
    const button = byId("saveCategoryButton");
    setBusy(button, true);
    try {
      await api(id ? `/api/categories/${id}` : "/api/categories", {
        method: id ? "PUT" : "POST",
        body: JSON.stringify({ name })
      });
      resetCategoryForm();
      notify(id ? "Đã cập nhật thể loại." : "Đã thêm thể loại.");
      await loadCategories();
    } catch (error) {
      handleError(error);
    } finally {
      setBusy(button, false);
    }
  }

  function resetCategoryForm() {
    byId("categoryForm").reset();
    byId("categoryId").value = "";
    byId("categoryFormTitle").textContent = "Thêm thể loại";
    byId("saveCategoryButton").textContent = "Thêm thể loại";
    byId("cancelCategoryEdit").hidden = true;
  }

  async function handleCategoryAction(event) {
    const button = event.target.closest("[data-action]");
    if (!button) return;
    const categoryId = Number(button.dataset.id);
    const category = [...byId("categoriesTable").rows]
      .map((row) => ({ id: Number(row.cells[0].textContent), name: row.cells[1].textContent }))
      .find((item) => item.id === categoryId);
    if (!category) return;

    if (button.dataset.action === "edit-category") {
      byId("categoryId").value = String(category.id);
      byId("categoryName").value = category.name;
      byId("categoryFormTitle").textContent = "Cập nhật thể loại";
      byId("saveCategoryButton").textContent = "Lưu thay đổi";
      byId("cancelCategoryEdit").hidden = false;
      byId("categoryName").focus();
      return;
    }

    if (button.dataset.action === "delete-category" &&
        window.confirm(`Xóa thể loại "${category.name}"? Thể loại đang có sách sẽ không xóa được.`)) {
      try {
        await api(`/api/categories/${category.id}`, { method: "DELETE" });
        notify("Đã xóa thể loại.");
        await loadCategories();
      } catch (error) {
        handleError(error);
      }
    }
  }

  async function loadLoans() {
    try {
      const loans = await api("/api/loans");
      renderLoans(loans);
    } catch (error) {
      handleError(error);
    }
  }

  async function loadMembers() {
    const select = byId("borrowMemberId");
    select.disabled = true;
    select.replaceChildren(new Option("Đang tải thành viên...", ""));
    byId("borrowMemberStatus").textContent = "Đang tải danh sách thành viên...";
    try {
      const members = await api("/api/users/members");
      if (!Array.isArray(members)) {
        throw new Error("API trả về danh sách thành viên không hợp lệ.");
      }
      state.members = members.map((member) => {
        if (!Number.isInteger(member.id) || member.id < 1 ||
            typeof member.fullName !== "string" || !member.fullName.trim()) {
          throw new Error("API trả về thành viên thiếu ID hoặc họ tên.");
        }
        return { id: member.id, fullName: member.fullName };
      });

      if (state.members.length === 0) {
        select.replaceChildren(new Option("Chưa có tài khoản Member", ""));
        byId("borrowMemberStatus").textContent =
          "Không tìm thấy tài khoản có vai trò Member.";
        return;
      }

      renderMemberOptions();
      byId("borrowMemberStatus").textContent =
        `${state.members.length} thành viên đã tải.`;
    } catch (error) {
      state.members = null;
      select.replaceChildren(new Option("Không tải được thành viên", ""));
      byId("borrowMemberStatus").textContent =
        "Không thể tải danh sách thành viên. Vui lòng thử làm mới.";
      handleError(error);
    }
  }

  function renderMemberOptions() {
    const select = byId("borrowMemberId");
    const currentValue = select.value;
    const members = state.members || [];

    select.replaceChildren(new Option(
      members.length ? "Chọn thành viên" : "Chưa có tài khoản Member",
      ""
    ));
    for (const member of members) {
      select.add(new Option(`${member.id} - ${member.fullName}`, String(member.id)));
    }
    if (members.some((member) => String(member.id) === currentValue)) {
      select.value = currentValue;
    }
    select.disabled = members.length === 0;
    byId("borrowMemberStatus").textContent = members.length
      ? `${members.length} thành viên đã tải.`
      : "Không tìm thấy tài khoản có vai trò Member.";
  }

  async function loadBorrowBookOptions() {
    const select = byId("borrowBookId");
    select.disabled = true;
    select.replaceChildren(new Option("Đang tải sách còn bản...", ""));
    byId("borrowBookStatus").textContent = "Đang tải danh sách sách còn bản...";
    try {
      const books = await loadAllBooks({ availability: "available" });
      select.replaceChildren(new Option(
        books.length ? "Chọn sách còn bản" : "Không có sách còn bản",
        ""
      ));
      for (const book of books) {
        select.add(new Option(
          `${book.title} — ${book.author} (còn ${book.availableCopies} bản) · #${book.id}`,
          String(book.id)
        ));
      }
      byId("borrowBookStatus").textContent = books.length
        ? `${books.length} đầu sách còn bản.`
        : "Hiện không có sách còn bản để mượn.";
    } catch (error) {
      select.replaceChildren(new Option("Không tải được danh sách sách", ""));
      byId("borrowBookStatus").textContent =
        "Không thể tải sách còn bản. Vui lòng thử làm mới.";
      handleError(error);
    } finally {
      select.disabled = false;
    }
  }

  function makeLoanStatus(loan) {
    const returned = loan.status === "Returned";
    const status = makeElement("span", `badge${returned ? " returned" : ""}`,
      returned ? "Đã trả" : "Đang mượn");
    const wrapper = document.createElement("span");
    wrapper.append(status);
    if (loan.isOverdue) wrapper.append(makeElement("span", "badge overdue", "Quá hạn"));
    return wrapper;
  }

  function renderLoans(loans) {
    const table = byId("loansTable");
    table.replaceChildren();
    const items = Array.isArray(loans) ? loans : [];
    byId("loanCount").textContent = `${items.length} lượt`;
    byId("loansEmpty").hidden = items.length > 0;
    for (const loan of items) {
      const row = document.createElement("tr");
      row.append(
        makeElement("td", "", loan.id),
        makeElement("td", "", loan.bookTitle),
        makeElement("td", "", `${loan.memberName} · #${loan.memberId}`),
        makeElement("td", "", formatDate(loan.borrowDate)),
        makeElement("td", "", formatDate(loan.dueDate)),
        document.createElement("td")
      );
      row.cells[5].append(makeLoanStatus(loan));
      const actionCell = document.createElement("td");
      if (loan.status === "Borrowed") {
        actionCell.append(actionButton("Ghi nhận trả", "", "return-loan", loan.id));
      } else {
        actionCell.textContent = `Đã trả ${formatDate(loan.returnDate)}`;
      }
      row.append(actionCell);
      table.append(row);
    }
  }

  async function submitBorrow(event) {
    event.preventDefault();
    const memberId = Number(byId("borrowMemberId").value);
    const bookId = Number(byId("borrowBookId").value);
    if (!Number.isInteger(memberId) || memberId < 1 ||
        !Number.isInteger(bookId) || bookId < 1) {
      notify("Vui lòng chọn thành viên và sách còn bản.", "error");
      return;
    }
    const button = event.submitter;
    setBusy(button, true);
    try {
      const loan = await api("/api/loans", {
        method: "POST",
        body: JSON.stringify({ memberId, bookId })
      });
      byId("borrowForm").reset();
      renderMemberOptions();
      notify(`Đã ghi mượn. Hạn trả: ${formatDate(loan.dueDate)}.`);
      await Promise.all([loadLoans(), loadStats(), loadBorrowBookOptions()]);
    } catch (error) {
      handleError(error);
    } finally {
      setBusy(button, false);
    }
  }

  async function handleLoanAction(event) {
    const button = event.target.closest("[data-action='return-loan']");
    if (!button || !window.confirm(`Ghi nhận trả lượt mượn #${button.dataset.id}?`)) return;
    setBusy(button, true);
    try {
      await api(`/api/loans/${button.dataset.id}/return`, { method: "POST" });
      notify("Đã ghi nhận trả sách.");
      await Promise.all([loadLoans(), loadStats()]);
    } catch (error) {
      handleError(error);
    } finally {
      setBusy(button, false);
    }
  }

  async function loadStats() {
    try {
      const stats = await api("/api/loans/stats");
      renderStats(stats);
    } catch (error) {
      handleError(error);
    }
  }

  function renderStats(stats) {
    const items = Array.isArray(stats) ? stats : [];
    const total = items.reduce((sum, item) => sum + Number(item.currentlyBorrowed || 0), 0);
    const cards = byId("statsCards");
    cards.replaceChildren();
    for (const [label, value] of [
      ["Tổng lượt đang mượn", total],
      ["Đầu sách đang được mượn", items.length],
      ["Quy tắc tính", "Bao gồm lượt quá hạn"]
    ]) {
      const card = makeElement("div", "stat-card");
      card.append(makeElement("span", "", label), makeElement("strong", "", value));
      cards.append(card);
    }

    const table = byId("statsTable");
    table.replaceChildren();
    byId("statsEmpty").hidden = items.length > 0;
    for (const item of items) {
      const row = document.createElement("tr");
      row.append(
        makeElement("td", "", `${item.bookTitle} · #${item.bookId}`),
        makeElement("td", "", item.currentlyBorrowed)
      );
      table.append(row);
    }
  }

  async function loadHistory() {
    try {
      const loans = await api("/api/loans/me");
      const items = Array.isArray(loans) ? loans : [];
      const table = byId("historyTable");
      table.replaceChildren();
      byId("historyEmpty").hidden = items.length > 0;
      for (const loan of items) {
        const row = document.createElement("tr");
        row.append(
          makeElement("td", "", loan.id),
          makeElement("td", "", loan.bookTitle),
          makeElement("td", "", formatDate(loan.borrowDate)),
          makeElement("td", "", formatDate(loan.dueDate)),
          makeElement("td", "", formatDate(loan.returnDate))
        );
        const statusCell = document.createElement("td");
        statusCell.append(makeLoanStatus(loan));
        row.append(statusCell);
        table.append(row);
      }
    } catch (error) {
      handleError(error);
    }
  }

  loginForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!loginForm.reportValidity()) return;
    const button = loginForm.querySelector("button[type='submit']");
    setBusy(button, true);
    try {
      const response = await api("/api/auth/login", {
        method: "POST",
        body: JSON.stringify({
          username: byId("username").value.trim(),
          password: byId("password").value
        })
      });
      showApplication(response);
      notify(`Đăng nhập thành công. Xin chào ${response.fullName}.`);
    } catch (error) {
      if (error instanceof ApiError && error.status === 401) {
        notify(error.message, "error");
      } else {
        handleError(error);
      }
    } finally {
      setBusy(button, false);
    }
  });

  byId("logoutButton").addEventListener("click", () => {
    clearSession();
    notify("Bạn đã đăng xuất.");
  });

  document.querySelectorAll("[data-view-link]").forEach((link) => {
    link.addEventListener("click", () => navigateTo(link.dataset.viewLink));
  });
  byId("menuButton").addEventListener("click", () => {
    byId("sidebar").classList.toggle("open");
  });

  byId("searchForm").addEventListener("submit", (event) => {
    event.preventDefault();
    state.page = 1;
    loadBooks();
  });
  byId("refreshCatalog").addEventListener("click", async (event) => {
    const button = event.currentTarget;
    setBusy(button, true);
    byId("searchForm").reset();
    state.page = 1;
    try {
      await loadBooks(true);
    } finally {
      setBusy(button, false);
    }
  });
  byId("previousPage").addEventListener("click", () => {
    if (state.page > 1) {
      state.page--;
      loadBooks();
    }
  });
  byId("nextPage").addEventListener("click", () => {
    if (state.page * pageSize < state.totalCount) {
      state.page++;
      loadBooks();
    }
  });
  byId("newBookButton").addEventListener("click", () => showBookForm());
  byId("bookForm").addEventListener("submit", submitBook);
  byId("cancelBookEdit").addEventListener("click", resetBookForm);
  byId("cancelBookForm").addEventListener("click", resetBookForm);
  byId("booksTable").addEventListener("click", handleBookAction);

  byId("categoryForm").addEventListener("submit", submitCategory);
  byId("cancelCategoryEdit").addEventListener("click", resetCategoryForm);
  byId("categoriesTable").addEventListener("click", handleCategoryAction);

  byId("borrowForm").addEventListener("submit", submitBorrow);
  byId("refreshLoans").addEventListener("click", () => {
    Promise.all([loadLoans(), loadBorrowBookOptions(), loadMembers()]);
  });
  byId("loansTable").addEventListener("click", handleLoanAction);
  byId("refreshStats").addEventListener("click", loadStats);
  byId("refreshHistory").addEventListener("click", loadHistory);

  restoreSession();
})();
