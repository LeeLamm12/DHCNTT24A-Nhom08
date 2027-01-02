(() => {
  "use strict";

  const MACHINE_STATUS_ACTIVE = 0;
  const MACHINE_STATUS_RETIRED = 1;
  const TITLE_MAX_LENGTH = 150;
  const DESCRIPTION_MAX_LENGTH = 4000;

  let accessToken = null;
  let currentMachine = null;

  const loadingPanel = document.getElementById("loading-panel");
  const errorPanel = document.getElementById("error-panel");
  const errorTitle = document.getElementById("error-title");
  const errorMessage = document.getElementById("error-message");

  const machinePanel = document.getElementById("machine-panel");
  const machineStatus = document.getElementById("machine-status");
  const machineCode = document.getElementById("machine-code");
  const labName = document.getElementById("lab-name");

  const loginPanel = document.getElementById("login-panel");
  const loginForm = document.getElementById("login-form");
  const loginEmail = document.getElementById("login-email");
  const loginPassword = document.getElementById("login-password");
  const loginSubmit = document.getElementById("login-submit");
  const loginError = document.getElementById("login-error");

  const reportPanel = document.getElementById("report-panel");
  const currentUserEmail = document.getElementById("current-user-email");
  const logoutBtn = document.getElementById("logout-btn");
  const reportForm = document.getElementById("report-form");
  const ticketCategory = document.getElementById("ticket-category");
  const ticketPriority = document.getElementById("ticket-priority");
  const ticketTitle = document.getElementById("ticket-title");
  const ticketDescription = document.getElementById("ticket-description");
  const titleCounter = document.getElementById("title-counter");
  const descriptionCounter = document.getElementById("description-counter");
  const reportSubmit = document.getElementById("report-submit");
  const reportError = document.getElementById("report-error");

  const successPanel = document.getElementById("success-panel");
  const successTicketCode = document.getElementById("success-ticket-code");
  const successMachineCode = document.getElementById("success-machine-code");
  const successLabName = document.getElementById("success-lab-name");
  const newReportBtn = document.getElementById("new-report-btn");
  const successLogoutBtn = document.getElementById("success-logout-btn");

  function setHidden(element, isHidden) {
    element.hidden = isHidden;
  }

  function showInlineError(element, message) {
    element.textContent = message;
    setHidden(element, false);
  }

  function clearInlineError(element) {
    element.textContent = "";
    setHidden(element, true);
  }

  function showBlockingError(title, message) {
    setHidden(loadingPanel, true);
    setHidden(loginPanel, true);
    setHidden(reportPanel, true);
    setHidden(successPanel, true);
    errorTitle.textContent = title;
    errorMessage.textContent = message;
    setHidden(errorPanel, false);
  }

  function renderMachineInfo(machine) {
    machineCode.textContent = machine.machineCode || "-";
    labName.textContent = machine.labName || "-";

    const isRetired = machine.status === MACHINE_STATUS_RETIRED;
    machineStatus.textContent = isRetired ? "Đã ngừng sử dụng" : "Đang hoạt động";
    machineStatus.classList.toggle("badge-active", !isRetired);
    machineStatus.classList.toggle("badge-retired", isRetired);
    setHidden(machinePanel, false);
  }

  function updateCounters() {
    titleCounter.textContent = `${ticketTitle.value.length}/${TITLE_MAX_LENGTH}`;
    descriptionCounter.textContent = `${ticketDescription.value.length}/${DESCRIPTION_MAX_LENGTH}`;
  }

  async function tryParseJson(response) {
    const contentType = response.headers.get("content-type") || "";
    if (!contentType.includes("json")) {
      return null;
    }

    try {
      return await response.json();
    } catch {
      return null;
    }
  }

  function extractProblemMessage(payload) {
    if (!payload || typeof payload !== "object") {
      return "";
    }

    if (typeof payload.detail === "string" && payload.detail.trim()) {
      return payload.detail.trim();
    }

    if (payload.errors && typeof payload.errors === "object") {
      const messages = [];
      for (const value of Object.values(payload.errors)) {
        if (Array.isArray(value)) {
          for (const item of value) {
            if (typeof item === "string" && item.trim()) {
              messages.push(item.trim());
            }
          }
        }
      }

      if (messages.length > 0) {
        return messages.join(" ");
      }
    }

    if (typeof payload.title === "string" && payload.title.trim()) {
      return payload.title.trim();
    }

    return "";
  }

  function mapHttpError(status, payload, context) {
    const serverMessage = extractProblemMessage(payload);

    switch (status) {
      case 400:
        return serverMessage || "Dữ liệu gửi lên không hợp lệ. Vui lòng kiểm tra lại.";
      case 401:
        if (context === "login") {
          return serverMessage || "Email hoặc mật khẩu không đúng.";
        }
        if (context === "ticket") {
          return "Phiên đăng nhập đã hết hạn hoặc không hợp lệ. Vui lòng đăng nhập lại.";
        }
        return "Không thể xác thực yêu cầu. Vui lòng thử lại.";
      case 403:
        return "Chỉ sinh viên và giảng viên mới được phép báo hỏng thiết bị.";
      case 404:
        if (context === "qr") {
          return "Mã QR không tồn tại hoặc không hợp lệ.";
        }
        if (context === "ticket") {
          return "Không tìm thấy thông tin máy cần báo hỏng.";
        }
        return "Không tìm thấy tài nguyên yêu cầu.";
      case 409:
        return serverMessage || "Xung đột dữ liệu: máy này có thể đã có phiếu đang mở cùng loại sự cố.";
      case 429:
        return "Bạn đã gửi quá nhiều yêu cầu. Vui lòng đợi một lát rồi thử lại.";
      default:
        return serverMessage || "Hệ thống đang gặp sự cố. Vui lòng thử lại sau.";
    }
  }

  function clearSession() {
    accessToken = null;
    currentUserEmail.textContent = "";
    loginPassword.value = "";
  }

  function showLoginView(message) {
    clearInlineError(reportError);
    setHidden(reportPanel, true);
    setHidden(successPanel, true);
    setHidden(loginPanel, false);
    if (message) {
      showInlineError(loginError, message);
    } else {
      clearInlineError(loginError);
    }
  }

  function showReportView() {
    clearInlineError(loginError);
    clearInlineError(reportError);
    setHidden(loginPanel, true);
    setHidden(successPanel, true);
    setHidden(reportPanel, false);
    updateCounters();
  }

  function resetReportForm() {
    reportForm.reset();
    ticketCategory.value = "0";
    ticketPriority.value = "1";
    updateCounters();
    clearInlineError(reportError);
  }

  async function loadMachineFromQr() {
    const params = new URLSearchParams(window.location.search);
    const token = (params.get("token") || "").trim();

    if (!token) {
      showBlockingError(
        "Thiếu mã QR",
        "Đường dẫn báo hỏng không có mã QR hợp lệ. Vui lòng quét lại mã QR dán trên thiết bị."
      );
      return;
    }

    try {
      const response = await fetch(`/api/qr-codes/${encodeURIComponent(token)}`, {
        method: "GET",
        headers: {
          Accept: "application/json"
        }
      });

      const payload = await tryParseJson(response);

      if (!response.ok) {
        const message = mapHttpError(response.status, payload, "qr");
        showBlockingError("Mã QR không hợp lệ", message);
        return;
      }

      if (!payload || typeof payload !== "object" || !payload.machineId) {
        showBlockingError(
          "Dữ liệu không hợp lệ",
          "Không thể đọc thông tin thiết bị từ mã QR. Vui lòng thử lại sau."
        );
        return;
      }

      currentMachine = {
        machineId: payload.machineId,
        machineCode: typeof payload.machineCode === "string" ? payload.machineCode : "",
        labId: payload.labId,
        labName: typeof payload.labName === "string" ? payload.labName : "",
        status: payload.status
      };

      renderMachineInfo(currentMachine);
      setHidden(loadingPanel, true);

      if (currentMachine.status === MACHINE_STATUS_RETIRED) {
        showBlockingError(
          "Thiết bị đã ngừng sử dụng",
          "Máy này đã ngừng sử dụng nên không thể tiếp nhận phiếu báo hỏng mới."
        );
        return;
      }

      if (currentMachine.status !== MACHINE_STATUS_ACTIVE) {
        showBlockingError(
          "Trạng thái thiết bị không hợp lệ",
          "Không thể gửi báo hỏng cho thiết bị này. Vui lòng liên hệ quản trị phòng máy."
        );
        return;
      }

      showLoginView("");
    } catch {
      showBlockingError(
        "Lỗi kết nối",
        "Không thể kết nối đến máy chủ. Vui lòng kiểm tra mạng và tải lại trang."
      );
    }
  }

  async function handleLoginSubmit(event) {
    event.preventDefault();
    clearInlineError(loginError);

    const email = loginEmail.value.trim();
    const password = loginPassword.value;

    if (!email || !password) {
      showInlineError(loginError, "Vui lòng nhập đầy đủ email và mật khẩu.");
      return;
    }

    if (!loginEmail.checkValidity()) {
      showInlineError(loginError, "Địa chỉ email không đúng định dạng.");
      return;
    }

    loginSubmit.disabled = true;
    loginSubmit.textContent = "Đang đăng nhập...";

    try {
      const response = await fetch("/api/auth/login", {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          Accept: "application/json"
        },
        body: JSON.stringify({ email, password })
      });

      const payload = await tryParseJson(response);

      if (!response.ok) {
        const message = mapHttpError(response.status, payload, "login");
        showInlineError(loginError, message);
        return;
      }

      const token = payload && typeof payload.accessToken === "string"
        ? payload.accessToken
        : "";

      if (!token) {
        showInlineError(loginError, "Phản hồi đăng nhập không hợp lệ. Vui lòng thử lại.");
        return;
      }

      accessToken = token;
      currentUserEmail.textContent = email;
      loginPassword.value = "";
      showReportView();
    } catch {
      showInlineError(loginError, "Không thể kết nối đến máy chủ. Vui lòng kiểm tra mạng và thử lại.");
    } finally {
      loginSubmit.disabled = false;
      loginSubmit.textContent = "Đăng nhập";
    }
  }

  async function handleReportSubmit(event) {
    event.preventDefault();
    clearInlineError(reportError);

    if (!currentMachine || currentMachine.status !== MACHINE_STATUS_ACTIVE) {
      showBlockingError(
        "Không thể báo hỏng",
        "Thông tin thiết bị không còn hợp lệ. Vui lòng quét lại mã QR."
      );
      return;
    }

    if (!accessToken) {
      showLoginView("Vui lòng đăng nhập trước khi gửi báo hỏng.");
      return;
    }

    const category = Number.parseInt(ticketCategory.value, 10);
    const priority = Number.parseInt(ticketPriority.value, 10);
    const title = ticketTitle.value.trim();
    const description = ticketDescription.value.trim();

    if (!Number.isInteger(category) || category < 0 || category > 4) {
      showInlineError(reportError, "Loại sự cố không hợp lệ.");
      return;
    }

    if (!Number.isInteger(priority) || priority < 0 || priority > 3) {
      showInlineError(reportError, "Mức độ ưu tiên không hợp lệ.");
      return;
    }

    if (!title) {
      showInlineError(reportError, "Vui lòng nhập tiêu đề sự cố.");
      return;
    }

    if (title.length > TITLE_MAX_LENGTH) {
      showInlineError(reportError, `Tiêu đề tối đa ${TITLE_MAX_LENGTH} ký tự.`);
      return;
    }

    if (!description) {
      showInlineError(reportError, "Vui lòng nhập mô tả chi tiết sự cố.");
      return;
    }

    if (description.length > DESCRIPTION_MAX_LENGTH) {
      showInlineError(reportError, `Mô tả chi tiết tối đa ${DESCRIPTION_MAX_LENGTH} ký tự.`);
      return;
    }

    reportSubmit.disabled = true;
    reportSubmit.textContent = "Đang gửi...";

    try {
      const response = await fetch("/api/tickets", {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          Accept: "application/json",
          Authorization: `Bearer ${accessToken}`
        },
        body: JSON.stringify({
          machineId: currentMachine.machineId,
          category,
          priority,
          title,
          description
        })
      });

      const payload = await tryParseJson(response);

      if (!response.ok) {
        const message = mapHttpError(response.status, payload, "ticket");
        if (response.status === 401) {
          clearSession();
          showLoginView(message);
          return;
        }
        showInlineError(reportError, message);
        return;
      }

      const ticketCode = payload && typeof payload.code === "string" && payload.code.trim()
        ? payload.code.trim()
        : (payload && typeof payload.id === "string" ? payload.id : "-");

      successTicketCode.textContent = ticketCode;
      successMachineCode.textContent = currentMachine.machineCode || "-";
      successLabName.textContent = currentMachine.labName || "-";

      setHidden(reportPanel, true);
      setHidden(successPanel, false);
    } catch {
      showInlineError(reportError, "Không thể kết nối đến máy chủ. Vui lòng kiểm tra mạng và thử lại.");
    } finally {
      reportSubmit.disabled = false;
      reportSubmit.textContent = "Gửi báo hỏng";
    }
  }

  function handleLogout() {
    clearSession();
    resetReportForm();
    showLoginView("");
  }

  function handleNewReport() {
    resetReportForm();
    showReportView();
  }

  loginForm.addEventListener("submit", handleLoginSubmit);
  reportForm.addEventListener("submit", handleReportSubmit);
  ticketTitle.addEventListener("input", updateCounters);
  ticketDescription.addEventListener("input", updateCounters);
  logoutBtn.addEventListener("click", handleLogout);
  successLogoutBtn.addEventListener("click", handleLogout);
  newReportBtn.addEventListener("click", handleNewReport);

  loadMachineFromQr();
})();
