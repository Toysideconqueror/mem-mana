(() => {
  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

  /* ---------- Reveal on scroll ---------- */
  const reveals = document.querySelectorAll(".reveal");
  if ("IntersectionObserver" in window) {
    const io = new IntersectionObserver(
      (entries) => {
        entries.forEach((e) => {
          if (!e.isIntersecting) return;
          e.target.classList.add("in");
          e.target.querySelectorAll(".funnel-bar i").forEach((bar) => {
            bar.style.width = bar.dataset.w + "%";
          });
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
    document.querySelectorAll(".funnel-bar i").forEach((b) => (b.style.width = b.dataset.w + "%"));
  }

  /* ---------- Specular highlight follows pointer ---------- */
  document.addEventListener(
    "pointermove",
    (ev) => {
      const el = ev.target.closest && ev.target.closest(".glass");
      if (!el) return;
      const r = el.getBoundingClientRect();
      el.style.setProperty("--mx", ev.clientX - r.left + "px");
      el.style.setProperty("--my", ev.clientY - r.top + "px");
    },
    { passive: true }
  );

  /* ---------- Hero panel tilt ---------- */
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

  /* ---------- Mobile nav ---------- */
  const toggle = document.querySelector(".nav-toggle");
  const menu = document.getElementById("mobile-menu");
  const setMenu = (open) => {
    toggle.setAttribute("aria-expanded", String(open));
    toggle.setAttribute("aria-label", open ? "Đóng menu" : "Mở menu");
    menu.hidden = !open;
  };
  toggle.addEventListener("click", () => setMenu(menu.hidden));
  menu.addEventListener("click", (e) => e.target.closest("a") && setMenu(false));

  /* ---------- Slot booking demo ---------- */
  const CLASS_TIME = { from: 14 * 60, to: 16 * 60, label: "lịch học 14:00–16:00" };
  const DURATION = 45; // phút mỗi ca
  const initialSlots = () => [
    { id: "s1", time: "08:00", cap: 3, others: 1, interviewer: "Lê Hà" },
    { id: "s2", time: "09:00", cap: 3, others: 3, interviewer: "Lê Hà" },
    { id: "s3", time: "10:00", cap: 3, others: 1, interviewer: "Trần Minh" },
    { id: "s4", time: "13:00", cap: 3, others: 2, interviewer: "Trần Minh" },
    { id: "s5", time: "14:30", cap: 3, others: 0, interviewer: "Phạm Vy" },
  ];
  let slots = initialSlots();
  let mine = "s3";
  let busy = false;

  const slotsEl = document.getElementById("slots");
  const toast = document.getElementById("toast");
  const raceBtn = document.getElementById("race-btn");
  const resetBtn = document.getElementById("reset-btn");

  const toMin = (t) => {
    const [h, m] = t.split(":").map(Number);
    return h * 60 + m;
  };
  const taken = (s) => s.others + (s.id === mine ? 1 : 0);
  const left = (s) => s.cap - taken(s);
  const conflicts = (s) => {
    const a = toMin(s.time);
    return a < CLASS_TIME.to && a + DURATION > CLASS_TIME.from;
  };

  const say = (msg, bad = false) => {
    toast.textContent = msg;
    toast.classList.toggle("bad", bad);
  };
  const pulse = (id, cls) => {
    const el = slotsEl.querySelector(`[data-id="${id}"]`);
    if (!el || reduceMotion) return;
    el.classList.remove(cls);
    void el.offsetWidth;
    el.classList.add(cls);
  };

  function render() {
    slotsEl.innerHTML = "";
    slots.forEach((s) => {
      const isMine = s.id === mine;
      const full = left(s) <= 0 && !isMine;
      const clash = conflicts(s);
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "slot" + (isMine ? " mine" : "") + (full ? " full" : "") + (clash ? " conflict" : "");
      btn.dataset.id = s.id;
      btn.setAttribute("role", "listitem");
      if (full) btn.setAttribute("aria-disabled", "true");
      let meta;
      if (isMine) meta = "Ca của bạn";
      else if (full) meta = "Hết chỗ";
      else if (clash) meta = `Trùng lịch học · còn ${left(s)}`;
      else meta = `Còn ${left(s)} chỗ`;
      const seats = Array.from({ length: s.cap }, (_, i) => `<i class="${i < taken(s) ? "taken" : ""}"></i>`).join("");
      btn.innerHTML = `
        <span class="slot-time">${s.time}</span>
        <span class="seats" aria-hidden="true">${seats}</span>
        <span class="slot-meta">${meta}</span>
        <span class="slot-meta">PV: ${s.interviewer}</span>`;
      btn.setAttribute("aria-label", `Ca ${s.time}, ${meta}, người phỏng vấn ${s.interviewer}`);
      slotsEl.appendChild(btn);
    });
  }

  slotsEl.addEventListener("click", (e) => {
    const btn = e.target.closest(".slot");
    if (!btn || busy) return;
    const s = slots.find((x) => x.id === btn.dataset.id);
    if (s.id === mine) return say(`Bạn đang giữ ca ${s.time}. Chọn một ca khác để đổi.`);
    if (left(s) <= 0) {
      pulse(s.id, "shake");
      return say(`Ca ${s.time} đã đủ người. ClubPass chỉ cho chọn ca còn chỗ.`, true);
    }
    if (conflicts(s)) {
      pulse(s.id, "shake");
      return say(`Không đổi được: ca ${s.time} trùng ${CLASS_TIME.label} của bạn. Ca cũ vẫn được giữ.`, true);
    }
    const old = slots.find((x) => x.id === mine);
    mine = s.id;
    render();
    pulse(s.id, "flash");
    say(`Đã đổi từ ${old.time} sang ${s.time}. Chỗ cũ được trả lại ngay cho người khác.`);
  });

  raceBtn.addEventListener("click", () => {
    if (busy) return;
    busy = true;
    slots = initialSlots();
    mine = "s3";
    const target = slots.find((x) => x.id === "s4");
    render();
    say(`Ca ${target.time} còn đúng 1 chỗ. Bạn và Lan cùng bấm chọn…`);
    pulse(target.id, "flash");
    const youWin = Math.random() < 0.5;
    setTimeout(() => {
      if (youWin) {
        mine = target.id;
        render();
        pulse(target.id, "flash");
        say(`Yêu cầu của bạn đến trước 8 ms nên bạn giữ chỗ. Lan được báo ngay "ca vừa hết chỗ" và chọn ca khác. Không ai bị xếp trùng.`);
      } else {
        target.others += 1;
        render();
        pulse(target.id, "shake");
        say(`Yêu cầu của Lan đến trước 8 ms nên Lan giữ chỗ. Bạn được báo ngay "ca vừa hết chỗ" và vẫn giữ ca 10:00.`, true);
      }
      busy = false;
    }, reduceMotion ? 0 : 900);
  });

  resetBtn.addEventListener("click", () => {
    slots = initialSlots();
    mine = "s3";
    busy = false;
    render();
    say("Chọn một ca để đổi.");
  });

  render();

  /* ---------- Permission demo ---------- */
  const roles = {
    board: {
      note: "Ban tuyển thấy toàn bộ hồ sơ và nhận xét để tổng hợp kết quả.",
      state: "open",
      status: "Qua sơ tuyển",
    },
    assigned: {
      note: "Trần Minh được phân công phỏng vấn Nguyễn An nên đọc và sửa được nhận xét này.",
      state: "open",
      status: "Qua sơ tuyển",
    },
    other: {
      note: "Người phỏng vấn khác thấy lịch chung nhưng không đọc được nhận xét của hồ sơ không được giao.",
      state: "locked",
      lock: "Không được phân công hồ sơ này",
      status: "Qua sơ tuyển",
    },
    candidate: {
      note: "Ứng viên chỉ thấy trạng thái và kết quả đã công bố. Nhận xét nội bộ không bao giờ được gửi về trình duyệt của ứng viên.",
      state: "hidden",
      lock: "Nhận xét nội bộ không hiển thị với ứng viên",
      status: "Chờ kết quả vòng 2",
    },
  };
  const tabs = document.querySelectorAll(".seg [role=tab]");
  const note = document.getElementById("note");
  const noteText = document.getElementById("perm-note");
  const lockText = document.getElementById("lock-text");
  const status = document.getElementById("perm-status");

  const setRole = (key) => {
    const r = roles[key];
    tabs.forEach((t) => t.setAttribute("aria-selected", String(t.dataset.role === key)));
    noteText.textContent = r.note;
    status.textContent = r.status;
    note.classList.toggle("locked", r.state !== "open");
    note.classList.toggle("hidden-note", r.state === "hidden");
    if (r.lock) lockText.textContent = r.lock;
  };
  tabs.forEach((t) => t.addEventListener("click", () => setRole(t.dataset.role)));
  document.querySelector(".seg").addEventListener("keydown", (e) => {
    if (e.key !== "ArrowRight" && e.key !== "ArrowLeft") return;
    const list = [...tabs];
    const i = list.findIndex((t) => t.getAttribute("aria-selected") === "true");
    const next = list[(i + (e.key === "ArrowRight" ? 1 : list.length - 1)) % list.length];
    next.focus();
    setRole(next.dataset.role);
  });
  setRole("board");
})();
