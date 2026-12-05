// Content script de preenchimento estritamente assistido (Human-in-the-Loop).
// Nunca submete formulários automaticamente e nunca interage com CAPTCHA ou 2FA.

chrome.runtime.onMessage.addListener((msg, _sender, sendResponse) => {
  if (!msg || msg.type !== "ATS_ASSISTED_FILL" || !msg.payload) {
    return;
  }

  const payload = msg.payload;
  let filledCount = 0;

  const setInputValue = (el, value) => {
    if (!el || !value || el.disabled || el.readOnly) return false;
    el.focus();
    el.value = value;
    el.dispatchEvent(new Event("input", { bubbles: true }));
    el.dispatchEvent(new Event("change", { bubbles: true }));
    return true;
  };

  const fields = Array.from(document.querySelectorAll("input[type='text'], input[type='email'], input[type='tel'], textarea"));
  const email = (payload.contato || []).find((c) => c.includes("@")) || "";

  for (const el of fields) {
    const hint = `${el.name || ""} ${el.id || ""} ${el.placeholder || ""} ${el.getAttribute("aria-label") || ""}`.toLowerCase();
    if ((hint.includes("nome") || hint.includes("name")) && payload.nome) {
      if (setInputValue(el, payload.nome)) filledCount++;
    } else if (hint.includes("email") && email) {
      if (setInputValue(el, email)) filledCount++;
    } else if ((hint.includes("cargo") || hint.includes("headline") || hint.includes("objetivo")) && payload.cargo_alvo) {
      if (setInputValue(el, payload.cargo_alvo)) filledCount++;
    } else if ((hint.includes("resumo") || hint.includes("summary") || hint.includes("sobre")) && payload.resumo_ats) {
      if (setInputValue(el, payload.resumo_ats)) filledCount++;
    }
  }

  sendResponse({ ok: true, filledCount, humanReviewRequired: true });
});
