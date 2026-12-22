"use strict";
window.startGame = (game, hz, units) => {
  const call = (name, ...args) => game.invokeMethod(name, ...args);
  const el = id => document.getElementById(id);
  const canvas = el("map");
  const ctx = canvas.getContext("2d");
  const keys = new Set();
  const slot = "gregtorio.foundation.v1";
  let size = innerHeight < 740 ? 32 : 40, rotated = false, pointer, dirty = true, region, lastRegion;
  let cameraX = 0, cameraY = 0;
  let player = call("Advance", 0, 0, 0, 0);
  const report = text => el("result").textContent = text;

  let mode = "mine", rigs = 0;
  function icon(canvas, name) {
    const c = canvas.getContext("2d");
    c.imageSmoothingEnabled = false;
    c.drawImage(art.sprites[name] || art.sprites.test_rig, 0, 0, canvas.width, canvas.height);
  }

  function row(item, recipe) {
    const div = document.createElement("div");
    div.className = "row";
    const image = document.createElement("canvas");
    image.width = image.height = 26;
    icon(image, item.id.split(":")[1]);
    const amount = document.createElement("span");
    amount.textContent = recipe ? item.count + " / " + item.cost : item.count;
    if (recipe && item.count >= item.cost) amount.className = "ready";
    div.append(image, item.name, amount);
    return div;
  }
  function refresh() {
    const data = call("Inventory");
    rigs = data.available;
    el("capacity").textContent = data.used + " / " + data.capacity;
    el("meter").max = data.capacity;
    el("meter").value = data.used;
    el("items").replaceChildren(...data.items.filter(i => i.count).map(i => row(i, false)));
    el("recipe").replaceChildren(...data.items.filter(i => i.cost).map(i => row(i, true)));
    el("craft").disabled = !!data.craftError;
    el("craft").title = data.craftError || "Craft selected building";
  }
  function select(action) {
    closePanel();
    mode = action;
    for (const id of ["mine", "build", "inspect"]) el(id).setAttribute("aria-pressed", id === mode);
    dirty = true;
    report(mode === "inspect" ? "Click a machine to inspect" : mode === "mine" ? "Click to mine · Shift-click to return one" :
      rigs ? "Click to place · R rotates" : "Craft first");
  }
  el("mine").onclick = () => select("mine");
  el("build").onclick = () => select("build");
  el("craft").onclick = () => call("Act", 0, 0, false, "craft");
  el("inventory").onclick = () => {
    el("panel").hidden = !el("panel").hidden;
    el("inventory").setAttribute("aria-expanded", !el("panel").hidden);
  };
  if (innerWidth < 850 || innerHeight < 620) el("inventory").click();

  let selected = 0, working = false, lastPanel = 0, movesKey = "", recipeKey = "";
  let structures = [], structureTime, structureKey, structureRegion;
  const operate = (action, key = "", amount = 0) => call("Operate", selected, action, key, amount);
  function closePanel() {
    working = false;
    selected = 0;
    movesKey = recipeKey = "";
    el("machine").hidden = true;
    dirty = true;
  }
  for (const b of call("Buildings")) el("building").add(new Option(b.label, b.key));
  el("building").onchange = e => { call("Choose", e.target.value); refresh(); dirty = true; };
  el("inspect").onclick = () => select("inspect");
  el("close").onclick = closePanel;
  el("process").onchange = e => { working = false; operate("configure", e.target.value); };
  el("cancel").onclick = () => { working = false; operate("cancel"); };
  el("enable").onclick = () => operate("enable", "", Number(el("enable").dataset.next));
  el("vent").onclick = () => {
    if (confirm("Remove this drained machine and permanently discard its remaining heat?")) operate("vent");
  };
  el("work").onpointerdown = e => {
    if (e.button !== 0) return;
    el("work").setPointerCapture(e.pointerId);
    working = true;
  };
  for (const event of ["pointercancel", "pointerup", "lostpointercapture"])
    el("work").addEventListener(event, () => working = false);
  for (const event of ["blur", "pagehide"]) window.addEventListener(event, () => working = false);
  document.addEventListener("visibilitychange", () => working = false);
  function panel() {
    const p = selected && call("Panel", selected);
    if (!p) { closePanel(); return false; }
    el("machine").hidden = false;
    el("title").textContent = p.title;
    el("state").textContent = p.state + " · Pack " + el("capacity").textContent;
    const process = el("process");
    const options = JSON.stringify(p.recipes);
    if (options !== recipeKey) {
      process.replaceChildren(new Option("Choose a recipe…",""), ...p.recipes.map(r => new Option(r.label,r.key)));
      process.options[0].disabled = true;
      recipeKey = options;
    }
    process.hidden = !p.recipes.length;
    process.value = p.selected;
    process.disabled = p.active;
    process.title = p.active ? "Finish or cancel before switching" : "";
    el("details").textContent = p.details;
    el("progress").hidden = !p.duration;
    el("progress").max = p.duration || 1;
    el("progress").value = p.progress;
    el("ticks").textContent = p.duration ? p.progress + " / " + p.duration + " ticks" : "";
    el("enable").hidden = !p.fuel || !p.selected;
    el("enable").textContent = p.enabled ? "Pause" : "Enable";
    el("enable").dataset.next = p.enabled ? "0" : "1";
    el("work").hidden = !p.manual || !p.selected;
    el("cancel").hidden = !p.active;
    el("vent").hidden = !p.heat;
    el("buffers").textContent = p.buffers;
    const actions = JSON.stringify(p.transfers);
    if (actions !== movesKey) {
      el("moves").replaceChildren(...p.transfers.map(t => {
        const button = document.createElement("button");
        button.textContent = t.label + " (max " + t.max + ")";
        button.onclick = e => operate("transfer", t.key, e.shiftKey ? t.max : 1);
        return button;
      }));
      movesKey = actions;
    }
    return true;
  }

  function resize() {
    canvas.width = innerWidth;
    canvas.height = innerHeight;
    dirty = true;
  }
  resize();
  addEventListener("resize", resize);
  addEventListener("blur", () => keys.clear());
  addEventListener("keyup", e => keys.delete(e.code));
  addEventListener("keydown", e => {
    if (e.ctrlKey || e.metaKey || e.altKey || e.repeat) return;
    const command = { KeyE:"inspect", Escape:"close", KeyR:"rotate", KeyB:"build", KeyM:"mine", KeyI:"inventory", KeyC:"craft" }[e.code];
    if (command) {
      if (command === "craft" && el("craft").disabled) report(el("craft").title);
      else el(command).click();
    }
    keys.add(e.code);
  });
  el("rotate").onclick = () => { rotated = !rotated; select("build"); };
  el("save").onclick = () => {
    try {
      const previous = localStorage.getItem(slot);
      if (previous !== null) {
        call("Validate", previous);
        localStorage.setItem(slot + ".bak", previous);
      }
      localStorage.setItem(slot, call("Save"));
      report("Saved in this browser");
    } catch { report("Save failed · Check storage or existing save"); }
  };
  el("load").onclick = () => {
    try {
      const json = localStorage.getItem(slot);
      if (json === null) return report("No local save");
      call("Load", json);
      closePanel();
      player = call("Advance", 0, 0, 0, 0);
      lastRegion = null;
      dirty = true;
      refresh();
      report("Loaded");
    } catch { report("Cannot read this save"); }
  };
  const tile = e => [Math.floor((e.clientX - cameraX) / size), Math.floor((e.clientY - cameraY) / size)];
  canvas.onmousemove = e => { pointer = e; dirty = true; };
  canvas.onmouseleave = () => { pointer = null; dirty = true; };
  canvas.oncontextmenu = e => e.preventDefault();
  canvas.onmousedown = e => {
    if (e.button === 0 && mode === "inspect") {
      closePanel();
      selected = call("Target", ...tile(e));
      if (!panel()) report("Choose a machine or crate");
      return;
    }
    if (e.button === 2) {
      const id = call("Target", ...tile(e));
      if (id && call("Panel", id)?.heat) {
        closePanel();
        selected = id;
        panel();
        report("Drain buffers, then confirm heat vent");
        return;
      }
    }
    if (e.button === 0 || e.button === 2)
      call("Act", ...tile(e), rotated, e.button === 2 ? "remove" :
        mode === "mine" && e.shiftKey ? "return" : mode);
  };
  canvas.onwheel = e => {
    e.preventDefault();
    size = Math.max(16, Math.min(96, size - Math.sign(e.deltaY) * 8));
    dirty = true;
  };

  function draw() {
    cameraX = Math.round(canvas.width / 2 - player.x * size / units);
    cameraY = Math.round(canvas.height / 2 - player.y * size / units);
    const left = Math.floor(-cameraX / size), top = Math.floor(-cameraY / size);
    const w = Math.ceil(canvas.width / size) + 1, h = Math.ceil(canvas.height / size) + 1;
    const key = [left, top, w, h].join();
    if (lastRegion !== key) {
      region = call("Region", left, top, w, h);
      lastRegion = key;
    }
    ctx.setTransform(size / 32, 0, 0, size / 32, cameraX, cameraY);
    ctx.imageSmoothingEnabled = false;
    for (let i = 0; i < region.length; i++) art.paint(ctx, left + i % w, top + Math.floor(i / w), region[i]);
    if (structureKey !== key || structureTime !== lastPanel || structureRegion !== region) {
      structures = call("Structures", left, top, w, h);
      structureKey = key;
      structureTime = lastPanel;
      structureRegion = region;
    }
    for (const b of structures) {
      const x = b.x * 32, y = b.y * 32;
      ctx.fillStyle = "#263844";
      ctx.fillRect(x,y,b.w*32,b.h*32);
      b.sprite.forEach((row,j) => [...row].forEach((ch,i) => {
        if (ch === ".") return;
        ctx.fillStyle = b.colors[+ch];
        ctx.fillRect(x+i*b.w*4,y+j*b.h*4,b.w*4,b.h*4);
      }));
      if (b.id === selected) {
        ctx.strokeStyle = "#ffc261";
        ctx.strokeRect(x,y,b.w*32,b.h*32);
      }
      if (b.blocked || b.running) {
        ctx.fillStyle = b.running ? "#91ffd1" : "#ffbc62";
        ctx.fillRect(x,y,13,14);
        ctx.fillStyle = "#101820";
        ctx.font = "bold 12px monospace";
        ctx.fillText(b.running ? "▶" : "!",x+2,y+11);
      }
    }
    ctx.drawImage(art.sprites.player, player.x * 32 / units - 16, player.y * 32 / units - 16, 32, 32);
    el("coords").textContent = "TERRA  " + Math.floor(player.x / units) + ", " + Math.floor(player.y / units);
    const tip = el("target");
    tip.hidden = true;
    if (!pointer) return;
    const [tx, ty] = tile(pointer);
    let cells;
    if (mode === "inspect") return;
    if (mode === "mine") {
      const info = call("Inspect", tx, ty);
      cells = [{x:tx, y:ty, reason:info.name ? info.reason : null}];
      if (!info.water && !info.name && info.reason !== "Occupied") return;
      tip.textContent = info.name ? info.name + " · " + info.remaining + " left" : "Test rig";
      if (info.water) tip.textContent = info.reason;
      else if (info.reason === "Occupied") tip.textContent = "E to inspect · Right click to recover";
      else if (info.reason) tip.textContent += " · " + info.reason;
      if (info.name && info.reason !== "Occupied") tip.textContent += " · Shift-click to return";
    } else {
      cells = call("Preview", tx, ty, rotated);
      tip.textContent = cells.find(c => c.reason)?.reason || (rigs ? "Buildable" : "Craft first");
    }
    tip.hidden = false;
    tip.style.left = Math.max(0, Math.min(innerWidth - tip.offsetWidth - 8, pointer.clientX + 16)) + "px";
    tip.style.top = Math.max(4, pointer.clientY - 48) + "px";
    ctx.strokeStyle = "white";
    ctx.lineWidth = 1.5;
    for (const cell of cells) {
      const x = cell.x * 32, y = cell.y * 32;
      ctx.fillStyle = cell.reason || (mode === "build" && !rigs) ? "#fb5a4966" : "#72ffe249";
      ctx.fillRect(x, y, 32, 32);
      ctx.strokeRect(x, y, 32, 32);
      if (cell.reason || (mode === "build" && !rigs)) {
        ctx.beginPath();
        ctx.moveTo(x, y); ctx.lineTo(x + 32, y + 32);
        ctx.moveTo(x + 32, y); ctx.lineTo(x, y + 32);
        ctx.stroke();
      }
    }
  }

  let previous = performance.now(), debt = 0;
  document.addEventListener("visibilitychange", () => { previous = performance.now(); keys.clear(); });
  function frame(now) {
    debt += Math.max(0, now - previous) * hz / 1000;
    previous = now;
    const ticks = Math.min(8, Math.floor(debt));
    debt -= ticks;
    if (ticks) {
      const axis = (a, b) => Number(keys.has(a)) - Number(keys.has(b));
      const next = call("Advance", ticks, axis("KeyD", "KeyA"), axis("KeyS", "KeyW"), working ? selected : 0);
      if (next.status) {
        report(next.status);
        if (selected) panel();
        refresh();
        lastRegion = null;
        dirty = true;
      }
      if (next.x !== player.x || next.y !== player.y) dirty = true;
      player = next;
    }
    if (now - lastPanel >= 150) {
      lastPanel = now;
      if (selected) panel();
      if (structures.length) dirty = true;
    }
    if (dirty) { draw(); dirty = false; }
    requestAnimationFrame(frame);
  }
  draw();
  refresh();
  el("loading").hidden = true;
  document.body.removeAttribute("inert");
  requestAnimationFrame(frame);
};
