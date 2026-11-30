(() => {
  const root = document.documentElement;
  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  const store = {
    get(k) { try { return localStorage.getItem(k); } catch (e) { return null; } },
    set(k, v) { try { localStorage.setItem(k, v); } catch (e) { /* bỏ qua */ } },
  };

  /* ---------- Ngôn ngữ ---------- */
  const EN = window.CP_EN || {};
  const STR = window.CP_STR;
  const viText = new Map();
  document.querySelectorAll("[data-i18n]").forEach((el) => viText.set(el, el.textContent.trim()));
  document.querySelectorAll("[data-i18n-html]").forEach((el) => viText.set(el, el.innerHTML.trim()));
  let lang = root.getAttribute("lang") === "en" ? "en" : "vi";
  const S = () => STR[lang];

  function applyLang(next) {
    lang = next;
    root.setAttribute("lang", lang);
    document.querySelectorAll("[data-i18n]").forEach((el) => {
      const v = lang === "en" ? EN[el.dataset.i18n] : viText.get(el);
      if (v != null) el.textContent = v;
    });
    document.querySelectorAll("[data-i18n-html]").forEach((el) => {
      const v = lang === "en" ? EN[el.dataset.i18nHtml] : viText.get(el);
      if (v != null) el.innerHTML = v;
    });
    document.querySelectorAll("[data-lang]").forEach((b) => b.setAttribute("aria-pressed", String(b.dataset.lang === lang)));
    document.title = S().title;
    syncThemeLabel();
    syncMenuLabel();
    renderSlots();
    if (!busy) say(lastMsg ? lastMsg() : S().pick, lastBad);
    setRole(currentRole);
  }
  document.querySelectorAll("[data-lang]").forEach((b) =>
    b.addEventListener("click", () => {
      store.set("cp-lang", b.dataset.lang);
      applyLang(b.dataset.lang);
    })
  );

  /* ---------- Giao diện sáng / tối ---------- */
  const themeBtn = document.getElementById("theme-switch");
  const metaTheme = document.querySelector('meta[name="theme-color"]');
  function syncThemeLabel() {
    const dark = root.getAttribute("data-theme") !== "light";
    themeBtn.setAttribute("aria-label", dark ? S().toLight : S().toDark);
    themeBtn.title = themeBtn.getAttribute("aria-label");
    metaTheme.setAttribute("content", dark ? "#050505" : "#ededed");
  }
  themeBtn.addEventListener("click", () => {
    const next = root.getAttribute("data-theme") === "light" ? "dark" : "light";
    root.classList.add("theme-anim");
    root.setAttribute("data-theme", next);
    store.set("cp-theme", next);
    syncThemeLabel();
    setTimeout(() => root.classList.remove("theme-anim"), 500);
  });

  /* ---------- Hiện dần khi cuộn ---------- */
  const reveals = document.querySelectorAll(".reveal");
  const fillFunnel = (scope) =>
    scope.querySelectorAll(".funnel-bar i").forEach((bar) => (bar.style.width = bar.dataset.w + "%"));
  if ("IntersectionObserver" in window) {
    const io = new IntersectionObserver(
      (entries) => {
        entries.forEach((e) => {
          if (!e.isIntersecting) return;
          e.target.classList.add("in");
          fillFunnel(e.target);
          io.unobserve(e.target);
        });
      },
      { threshold: 0.12, rootMargin: "0px 0px -40px 0px" }
    );
    reveals.forEach((el, i) => {
      el.style.transitionDelay = (i % 3) * 70 + "ms";
      io.observe(el);
    });
  } else {
    reveals.forEach((el) => el.classList.add("in"));
    fillFunnel(document);
  }

  /* ---------- Thanh tiến độ cuộn + đường quy trình ---------- */
  const bar = document.getElementById("progress-bar");
  const steps = document.getElementById("steps");
  const stepItems = steps ? [...steps.querySelectorAll(".step")] : [];
  let ticking = false;
  function onScroll() {
    ticking = false;
    const max = document.documentElement.scrollHeight - window.innerHeight;
    bar.style.transform = `scaleX(${max > 0 ? window.scrollY / max : 0})`;
    if (steps) {
      const r = steps.getBoundingClientRect();
      const mid = window.innerHeight * 0.6;
      const p = Math.min(1, Math.max(0, (mid - r.top) / r.height));
      steps.style.setProperty("--p", p.toFixed(4));
      stepItems.forEach((li) => {
        const dot = li.querySelector(".step-dot").getBoundingClientRect();
        li.classList.toggle("lit", dot.top + dot.height / 2 < mid);
      });
    }
  }
  window.addEventListener("scroll", () => {
    if (!ticking) { ticking = true; requestAnimationFrame(onScroll); }
  }, { passive: true });
  window.addEventListener("resize", onScroll);
  onScroll();

  /* ---------- Viền sáng theo con trỏ ---------- */
  document.addEventListener("pointermove", (ev) => {
    const el = ev.target.closest && ev.target.closest(".glass");
    if (!el) return;
    const r = el.getBoundingClientRect();
    el.style.setProperty("--mx", ev.clientX - r.left + "px");
    el.style.setProperty("--my", ev.clientY - r.top + "px");
  }, { passive: true });

  /* ---------- Nghiêng thẻ hero ---------- */
  const tilt = document.querySelector(".tilt");
  if (tilt && !reduceMotion && window.matchMedia("(pointer: fine)").matches) {
    const host = tilt.parentElement;
    host.addEventListener("pointermove", (ev) => {
      const r = host.getBoundingClientRect();
      const x = (ev.clientX - r.left) / r.width - 0.5;
      const y = (ev.clientY - r.top) / r.height - 0.5;
      tilt.style.transform = `perspective(900px) rotateY(${x * 8}deg) rotateX(${-y * 8}deg)`;
    });
    host.addEventListener("pointerleave", () => (tilt.style.transform = ""));
  }

  /* ---------- Menu mobile ---------- */
  const toggle = document.querySelector(".nav-toggle");
  const menu = document.getElementById("mobile-menu");
  function syncMenuLabel() {
    toggle.setAttribute("aria-label", menu.hidden ? S().menuOpen : S().menuClose);
  }
  const setMenu = (open) => {
    toggle.setAttribute("aria-expanded", String(open));
    menu.hidden = !open;
    syncMenuLabel();
  };
  toggle.addEventListener("click", () => setMenu(menu.hidden));
  menu.addEventListener("click", (e) => e.target.closest("a") && setMenu(false));

  /* ---------- Demo chọn ca ---------- */
  const CLASS_FROM = 14 * 60, CLASS_TO = 16 * 60, DURATION = 45;
  const initialSlots = () => [
    { id: "s1", time: "08:00", cap: 3, others: 1, who: "Lê Hà" },
    { id: "s2", time: "09:00", cap: 3, others: 3, who: "Lê Hà" },
    { id: "s3", time: "10:00", cap: 3, others: 1, who: "Trần Minh" },
    { id: "s4", time: "13:00", cap: 3, others: 2, who: "Trần Minh" },
    { id: "s5", time: "14:30", cap: 3, others: 0, who: "Phạm Vy" },
  ];
  let slots = initialSlots();
  let mine = "s3";
  let busy = false;
  let lastMsg = null; // hàm tạo lại thông báo theo ngôn ngữ hiện tại
  let lastBad = false;

  const slotsEl = document.getElementById("slots");
  const toast = document.getElementById("toast");
  const toMin = (t) => { const [h, m] = t.split(":").map(Number); return h * 60 + m; };
  const taken = (s) => s.others + (s.id === mine ? 1 : 0);
  const left = (s) => s.cap - taken(s);
  const clashes = (s) => { const a = toMin(s.time); return a < CLASS_TO && a + DURATION > CLASS_FROM; };

  function say(msg, bad = false) {
    toast.textContent = msg;
    toast.classList.toggle("bad", bad);
  }
  function tell(fn, bad = false) {
    lastMsg = fn;
    lastBad = bad;
    say(fn(), bad);
  }
  function pulse(id, cls) {
    const el = slotsEl.querySelector(`[data-id="${id}"]`);
    if (!el || reduceMotion) return;
    el.classList.remove(cls);
    void el.offsetWidth;
    el.classList.add(cls);
  }

  function renderSlots() {
    const s_ = S();
    slotsEl.innerHTML = "";
    slots.forEach((s) => {
      const isMine = s.id === mine;
      const full = left(s) <= 0 && !isMine;
      const clash = clashes(s);
      const meta = isMine ? s_.mine : full ? s_.full : clash ? s_.clashLeft(left(s)) : s_.left(left(s));
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "slot" + (isMine ? " mine" : "") + (full ? " full" : "") + (clash ? " clash" : "");
      btn.dataset.id = s.id;
      btn.setAttribute("role", "listitem");
      if (full) btn.setAttribute("aria-disabled", "true");
      const seats = Array.from({ length: s.cap }, (_, i) => `<i class="${i < taken(s) ? "taken" : ""}"></i>`).join("");
      btn.innerHTML = `<span class="slot-time">${s.time}</span><span class="seats" aria-hidden="true">${seats}</span><span class="slot-meta">${meta}</span><span class="slot-meta">${s_.by(s.who)}</span>`;
      btn.setAttribute("aria-label", `${s.time}, ${meta}, ${s_.by(s.who)}`);
      slotsEl.appendChild(btn);
    });
  }

  slotsEl.addEventListener("click", (e) => {
    const btn = e.target.closest(".slot");
    if (!btn || busy) return;
    const s = slots.find((x) => x.id === btn.dataset.id);
    if (s.id === mine) return tell(() => S().holding(s.time));
    if (left(s) <= 0) { pulse(s.id, "shake"); return tell(() => S().isFull(s.time), true); }
    if (clashes(s)) { pulse(s.id, "shake"); return tell(() => S().clash(s.time), true); }
    const old = slots.find((x) => x.id === mine).time;
    mine = s.id;
    renderSlots();
    pulse(s.id, "flash");
    tell(() => S().moved(old, s.time));
  });

  document.getElementById("race-btn").addEventListener("click", () => {
    if (busy) return;
    busy = true;
    slots = initialSlots();
    mine = "s3";
    const target = slots.find((x) => x.id === "s4");
    renderSlots();
    tell(() => S().raceStart(target.time));
    pulse(target.id, "flash");
    const youWin = Math.random() < 0.5;
    setTimeout(() => {
      if (youWin) {
        mine = target.id;
        renderSlots();
        pulse(target.id, "flash");
        tell(() => S().raceWin);
      } else {
        target.others += 1;
        renderSlots();
        pulse(target.id, "shake");
        tell(() => S().raceLose, true);
      }
      busy = false;
    }, reduceMotion ? 0 : 900);
  });

  document.getElementById("reset-btn").addEventListener("click", () => {
    slots = initialSlots();
    mine = "s3";
    busy = false;
    renderSlots();
    lastMsg = null;
    lastBad = false;
    say(S().pick);
  });

  /* ---------- Demo phân quyền ---------- */
  const tabs = [...document.querySelectorAll(".seg [role=tab]")];
  const note = document.getElementById("note");
  const permNote = document.getElementById("perm-note");
  const lockText = document.getElementById("lock-text");
  const status = document.getElementById("perm-status");
  let currentRole = "board";

  function setRole(key) {
    currentRole = key;
    const r = S().roles[key];
    tabs.forEach((t) => t.setAttribute("aria-selected", String(t.dataset.role === key)));
    permNote.textContent = r.note;
    status.textContent = r.status;
    note.classList.toggle("locked", key === "other" || key === "candidate");
    note.classList.toggle("hidden-note", key === "candidate");
    lockText.textContent = r.lock || "";
  }
  tabs.forEach((t) => t.addEventListener("click", () => setRole(t.dataset.role)));
  document.querySelector(".seg").addEventListener("keydown", (e) => {
    if (e.key !== "ArrowRight" && e.key !== "ArrowLeft") return;
    const i = tabs.findIndex((t) => t.dataset.role === currentRole);
    const next = tabs[(i + (e.key === "ArrowRight" ? 1 : tabs.length - 1)) % tabs.length];
    next.focus();
    setRole(next.dataset.role);
  });

  applyLang(lang);
})();
