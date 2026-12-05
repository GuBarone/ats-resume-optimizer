document.getElementById("fillBtn").addEventListener("click", async () => {
  const statusEl = document.getElementById("status");
  const raw = document.getElementById("payloadInput").value.trim();
  if (!raw) {
    statusEl.textContent = "Cole o JSON do payload antes de preencher.";
    return;
  }
  let payload;
  try {
    payload = JSON.parse(raw);
  } catch {
    statusEl.textContent = "JSON inválido.";
    return;
  }

  const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
  if (!tab || !tab.id) {
    statusEl.textContent = "Nenhuma aba ativa encontrada.";
    return;
  }

  chrome.tabs.sendMessage(tab.id, { type: "ATS_ASSISTED_FILL", payload }, (resp) => {
    if (chrome.runtime.lastError || !resp) {
      statusEl.textContent = "Abra uma vaga no Gupy, Indeed ou LinkedIn para preencher.";
      return;
    }
    statusEl.textContent = `${resp.filledCount} campo(s) preenchido(s). Revise antes de enviar.`;
  });
});
