/* ============================================================
   LEGION SKIRMISH — a tactical squad-combat game inspired by
   the Star Wars Legion tabletop system.
   ============================================================ */

const BOARD_COLS = 12, BOARD_ROWS = 8, ROUND_LIMIT = 6;
const DIRS8 = [[-1,-1],[0,-1],[1,-1],[-1,0],[1,0],[-1,1],[0,1],[1,1]];
const ATTACK_FACES = ['hit','hit','crit','surge','blank','blank'];
const DEFENSE_FACES = ['block','surge','blank','blank','blank','blank'];

const HEAVY_COVER = [{c:2,r:2},{c:9,r:5},{c:5,r:6},{c:6,r:1}];
const LIGHT_COVER  = [{c:3,r:5},{c:8,r:2},{c:4,r:1},{c:7,r:6},{c:6,r:4},{c:5,r:3}];
const OBJECTIVES   = [{c:3,r:3},{c:8,r:4}];

const UNIT_TEMPLATES = {
  luke:          { id:'luke', name:'Luke Skywalker', faction:'rebel', type:'Commander', icon:'🟢',
                   wounds:6, speed:2, courage:3, armor:0, atkType:'melee', atkDice:5, atkRangeMax:1, surgeHit:true },
  rebel_trooper: { id:'rebel_trooper', name:'Rebel Trooper Squad', faction:'rebel', type:'Corps', icon:'🔵',
                   wounds:4, speed:2, courage:2, armor:0, atkType:'ranged', atkDice:4, atkRangeMax:6, surgeHit:false },
  rebel_vet:     { id:'rebel_vet', name:'Rebel Veterans', faction:'rebel', type:'Special Forces', icon:'🟡',
                   wounds:3, speed:2, courage:2, armor:0, atkType:'ranged', atkDice:4, atkRangeMax:8, surgeHit:true },
  wookiee:       { id:'wookiee', name:'Wookiee Warriors', faction:'rebel', type:'Support', icon:'🟤',
                   wounds:5, speed:2, courage:2, armor:1, atkType:'ranged', atkDice:5, atkRangeMax:3, surgeHit:false },

  vader:         { id:'vader', name:'Darth Vader', faction:'empire', type:'Commander', icon:'⚫',
                   wounds:7, speed:2, courage:3, armor:2, atkType:'melee', atkDice:6, atkRangeMax:1, surgeHit:true },
  stormtrooper:  { id:'stormtrooper', name:'Stormtrooper Squad', faction:'empire', type:'Corps', icon:'⚪',
                   wounds:4, speed:2, courage:2, armor:0, atkType:'ranged', atkDice:4, atkRangeMax:6, surgeHit:false },
  royal_guard:   { id:'royal_guard', name:'Royal Guard', faction:'empire', type:'Special Forces', icon:'🔴',
                   wounds:4, speed:2, courage:3, armor:1, atkType:'melee', atkDice:5, atkRangeMax:1, surgeHit:true },
  atst:          { id:'atst', name:'AT-ST Walker', faction:'empire', type:'Support', icon:'🟣',
                   wounds:9, speed:1, courage:99, armor:2, atkType:'ranged', atkDice:6, atkRangeMax:8, surgeHit:false, immuneSuppression:true },
};
const REBEL_IDS  = ['luke','rebel_trooper','rebel_vet','wookiee'];
const EMPIRE_IDS = ['vader','stormtrooper','royal_guard','atst'];

const COMMAND_CARDS = [
  { id:'rapid',    name:'Rapid Advance', desc:'Target unit gains +1 Speed this round.',
    apply:(u)=>{ u.cc_speedBonus += 1; } },
  { id:'focus',    name:'Focused Fire',  desc:"Target unit's next attack this round rolls +1 die.",
    apply:(u)=>{ u.cc_attackBonus += 1; } },
  { id:'rally',    name:'Rally',         desc:'Remove all suppression and Pinned status from target unit.',
    apply:(u)=>{ u.tokens.suppression = 0; u.tokens.pinned = false; } },
  { id:'entrench', name:'Entrench',      desc:'Target unit gains a free Dodge token.',
    apply:(u)=>{ u.tokens.dodge = true; } },
];

let idCounter = 0;
function rid(){ return 'u' + (++idCounter); }
function key(c,r){ return c + ',' + r; }
function chebyshev(c0,r0,c1,r1){ return Math.max(Math.abs(c0-c1), Math.abs(r0-r1)); }
function shuffle(arr){ for(let i=arr.length-1;i>0;i--){ const j=Math.floor(Math.random()*(i+1)); [arr[i],arr[j]]=[arr[j],arr[i]]; } return arr; }
function rollDice(faces,n){ const out=[]; for(let i=0;i<n;i++) out.push(faces[Math.floor(Math.random()*faces.length)]); return out; }
function labelForFaction(f){ return f==='rebel' ? 'Rebel Alliance' : 'Galactic Empire'; }
function factionTag(f){ return f==='rebel' ? '<span class="lf-rebel">[Rebels]</span>' : '<span class="lf-empire">[Empire]</span>'; }

const state = {
  mode: 'ai',
  playerFaction: 'rebel',
  board: null,
  units: [],
  round: 1,
  activeFaction: 'rebel',
  firstFactionThisRound: 'rebel',
  vp: { rebel:0, empire:0 },
  damageDealt: { rebel:0, empire:0 },
  selectedUnitId: null,
  pendingAction: null,
  movedThisActivation: false,
  actedThisActivation: false,
  reachableTiles: [],
  targetableUnits: [],
  deployPhaseFaction: 'rebel',
  gameOver: false,
};

function isHumanControlled(faction){ return state.mode === 'hotseat' || faction === state.playerFaction; }
function getSelectedUnit(){ return state.units.find(u => u.uid === state.selectedUnitId) || null; }
function isOccupied(c,r){ return state.units.some(u => u.alive && u.col===c && u.row===r); }

function log(html, cls){
  const feed = document.getElementById('log-feed');
  const line = document.createElement('div');
  line.className = 'log-line' + (cls ? ' lf-' + cls : '');
  line.innerHTML = html;
  feed.appendChild(line);
}

/* ============================ BOARD / LOS ============================ */

function buildBoard(){
  const board = [];
  for(let r=0;r<BOARD_ROWS;r++){
    const row = [];
    for(let c=0;c<BOARD_COLS;c++) row.push({ terrain:'open', objective:false });
    board.push(row);
  }
  HEAVY_COVER.forEach(({c,r}) => board[r][c].terrain = 'heavy');
  LIGHT_COVER.forEach(({c,r}) => board[r][c].terrain = 'light');
  OBJECTIVES.forEach(({c,r}) => board[r][c].objective = true);
  return board;
}

function hasLOS(c0,r0,c1,r1){
  let x=c0, y=r0;
  const dx = Math.abs(c1-c0), dy = Math.abs(r1-r0);
  const sx = c1>c0 ? 1 : -1, sy = r1>r0 ? 1 : -1;
  let err = dx - dy;
  const pts = [];
  while(!(x===c1 && y===r1)){
    pts.push({x,y});
    const e2 = err*2;
    if(e2 > -dy){ err -= dy; x += sx; }
    if(e2 < dx){ err += dx; y += sy; }
  }
  for(const p of pts){
    if(p.x===c0 && p.y===r0) continue;
    if(state.board[p.y][p.x].terrain === 'heavy') return false;
  }
  return true;
}

/* ============================ UNITS / DEPLOY ============================ */

function createUnitInstances(faction){
  const ids = faction==='rebel' ? REBEL_IDS : EMPIRE_IDS;
  return ids.map(id => {
    const t = UNIT_TEMPLATES[id];
    return Object.assign({}, t, {
      uid: rid(), row:null, col:null, curWounds: t.wounds,
      tokens: { suppression:0, dodge:false, aim:false, pinned:false },
      activated:false, alive:true, cc_speedBonus:0, cc_attackBonus:0,
    });
  });
}

function startDeployment(){
  state.board = buildBoard();
  state.units = [...createUnitInstances('rebel'), ...createUnitInstances('empire')];
  showScreen('deploy');
  beginDeployForFaction('rebel');
}

function beginDeployForFaction(faction){
  state.deployPhaseFaction = faction;
  document.getElementById('deploy-side-label').textContent = labelForFaction(faction);
  if(!isHumanControlled(faction)){
    autoDeployFaction(faction);
    advanceDeployment();
  } else {
    state.selectedUnitId = null;
    renderDeployScreen();
  }
}

function autoDeployFaction(faction){
  const zoneCols = faction==='rebel' ? [0,1] : [10,11];
  const cells = [];
  zoneCols.forEach(c => { for(let r=0;r<BOARD_ROWS;r++) cells.push({c,r}); });
  shuffle(cells);
  state.units.filter(u => u.faction===faction).forEach((u,i) => {
    u.col = cells[i].c; u.row = cells[i].r;
  });
}

function advanceDeployment(){
  if(state.deployPhaseFaction === 'rebel') beginDeployForFaction('empire');
  else startBattle();
}

function placeSelectedUnit(c,r){
  const u = state.units.find(x => x.uid === state.selectedUnitId);
  if(!u) return;
  u.row = r; u.col = c;
  state.selectedUnitId = null;
  const curUnits = state.units.filter(x => x.faction === state.deployPhaseFaction);
  if(curUnits.every(x => x.row !== null)) advanceDeployment();
  else renderDeployScreen();
}

/* ============================ RENDER: DEPLOY ============================ */

function makeTileDiv(c,r){
  const t = state.board[r][c];
  const div = document.createElement('div');
  div.className = 'tile terrain-' + t.terrain;
  if(t.objective) div.classList.add('objective');
  div.dataset.c = c; div.dataset.r = r;
  return div;
}

function makeUnitTokenEl(u){
  const tok = document.createElement('div');
  tok.className = 'unit-token faction-' + u.faction +
    (u.uid===state.selectedUnitId ? ' selected' : '') +
    (u.activated ? ' activated' : '');
  tok.dataset.uid = u.uid;
  tok.textContent = u.icon;
  const badges = document.createElement('div');
  badges.className = 'tok-badges';
  if(u.tokens.suppression>0){ const b=document.createElement('span'); b.className='tok-badge sup'; b.textContent='S'+u.tokens.suppression; badges.appendChild(b); }
  if(u.tokens.pinned){ const b=document.createElement('span'); b.className='tok-badge pin'; b.textContent='P'; badges.appendChild(b); }
  if(u.tokens.dodge){ const b=document.createElement('span'); b.className='tok-badge dodge'; b.textContent='D'; badges.appendChild(b); }
  if(u.tokens.aim){ const b=document.createElement('span'); b.className='tok-badge aim'; b.textContent='A'; badges.appendChild(b); }
  tok.appendChild(badges);
  return tok;
}

function renderDeployScreen(){
  const boardEl = document.getElementById('board-deploy');
  boardEl.innerHTML = '';
  const selUnit = state.units.find(u => u.uid === state.selectedUnitId);
  for(let r=0;r<BOARD_ROWS;r++){
    for(let c=0;c<BOARD_COLS;c++){
      const div = makeTileDiv(c,r);
      if(c<=1) div.classList.add('zone-rebel');
      if(c>=10) div.classList.add('zone-empire');
      const occ = state.units.find(u => u.col===c && u.row===r);
      if(occ){
        div.appendChild(makeUnitTokenEl(occ));
      } else if(selUnit){
        const inZone = selUnit.faction==='rebel' ? c<=1 : c>=10;
        if(inZone){ div.classList.add('deployable'); }
      }
      boardEl.appendChild(div);
    }
  }
  renderDeployRosterPanels();
}

function renderDeployRosterPanels(){
  const cur = state.deployPhaseFaction;
  const other = cur==='rebel' ? 'empire' : 'rebel';
  const curEl = document.getElementById('deploy-roster');
  curEl.innerHTML = `<div class="setup-label">${labelForFaction(cur)} — click a unit, then a gold tile</div>`;
  state.units.filter(u => u.faction===cur).forEach(u => {
    const card = makeDeployCard(u);
    curEl.appendChild(card);
  });
  const otherEl = document.getElementById('deploy-roster-empty');
  otherEl.innerHTML = `<div class="setup-label">${labelForFaction(other)}</div>`;
  state.units.filter(u => u.faction===other).forEach(u => {
    otherEl.appendChild(makeDeployCard(u));
  });
}

function makeDeployCard(u){
  const card = document.createElement('div');
  const placed = u.row !== null;
  card.className = 'unit-card' + (u.uid===state.selectedUnitId ? ' is-selected' : '') + (placed ? ' is-activated' : '');
  card.innerHTML = `
    <div class="uc-head"><span class="uc-icon">${u.icon}</span><span class="uc-name">${u.name}</span></div>
    <div class="uc-type">${u.type}${placed ? ' · deployed' : ''}</div>
    <div class="uc-stats"><span>❤ ${u.wounds}</span><span>🏃 ${u.speed}</span><span>🎯 ${u.atkDice}d</span><span>🛡 ${u.armor}</span></div>
  `;
  if(!placed && u.faction === state.deployPhaseFaction){
    card.onclick = () => { state.selectedUnitId = u.uid; renderDeployScreen(); };
  }
  return card;
}

/* ============================ BATTLE ============================ */

function startBattle(){
  state.round = 1;
  state.vp = { rebel:0, empire:0 };
  state.damageDealt = { rebel:0, empire:0 };
  state.firstFactionThisRound = 'rebel';
  showScreen('battle');
  startRound();
}

function startRound(){
  state.units.forEach(u => { u.activated = false; u.cc_speedBonus = 0; u.cc_attackBonus = 0; });
  state.activeFaction = state.firstFactionThisRound;
  log(`<span class="lf-round">— Round ${state.round} begins —</span>`, '');
  renderBattleScreen();
  dealCommandCards();
}

function dealCommandCards(){
  processCommandCardsFor('rebel', () => processCommandCardsFor('empire', () => beginActivationPhase()));
}

function processCommandCardsFor(faction, next){
  const aliveUnits = state.units.filter(u => u.faction===faction && u.alive);
  if(aliveUnits.length===0){ next(); return; }
  if(!isHumanControlled(faction)){
    const card = COMMAND_CARDS[Math.floor(Math.random()*COMMAND_CARDS.length)];
    const target = pickAiCommandTarget(faction, card, aliveUnits);
    if(target){ card.apply(target); log(`${factionTag(faction)} plays <b>${card.name}</b> on ${target.name}.`, ''); }
    next();
    return;
  }
  const options = shuffle(COMMAND_CARDS.slice()).slice(0,2);
  showCommandCardModal(faction, options, aliveUnits, next);
}

function pickAiCommandTarget(faction, card, aliveUnits){
  if(card.id==='rally') return aliveUnits.slice().sort((a,b) => b.tokens.suppression - a.tokens.suppression)[0];
  if(card.id==='focus') return aliveUnits.find(u => u.atkType==='ranged') || aliveUnits[0];
  return aliveUnits[Math.floor(Math.random()*aliveUnits.length)];
}

function showCommandCardModal(faction, options, aliveUnits, next){
  openModal(`${labelForFaction(faction)} — Command Phase`);
  const body = document.getElementById('modal-body');
  body.innerHTML = '<p>Choose one command card to play this round:</p>';
  document.getElementById('modal-footer').innerHTML = '';
  options.forEach(card => {
    const btn = document.createElement('button');
    btn.className = 'card-option';
    btn.innerHTML = `<b>${card.name}</b><span>${card.desc}</span>`;
    btn.onclick = () => showCommandCardTargetPicker(faction, card, aliveUnits, next);
    body.appendChild(btn);
  });
}

function showCommandCardTargetPicker(faction, card, aliveUnits, next){
  const body = document.getElementById('modal-body');
  body.innerHTML = `<p>Choose a unit to receive <b>${card.name}</b>:</p>`;
  aliveUnits.forEach(u => {
    const btn = document.createElement('button');
    btn.className = 'card-option';
    btn.innerHTML = `<b>${u.icon} ${u.name}</b><span>${u.curWounds}/${u.wounds} wounds</span>`;
    btn.onclick = () => {
      card.apply(u);
      log(`${factionTag(faction)} plays <b>${card.name}</b> on ${u.name}.`, '');
      closeModal();
      next();
    };
    body.appendChild(btn);
  });
}

function openModal(title){
  document.getElementById('modal-title').textContent = title;
  document.getElementById('modal-overlay').classList.remove('hidden');
}
function closeModal(){ document.getElementById('modal-overlay').classList.add('hidden'); }

function beginActivationPhase(){
  renderBattleScreen();
  promptActivation();
}

/* ============================ ACTIVATION FLOW ============================ */

function checkFactionWiped(){
  const rebelAlive = state.units.some(u => u.faction==='rebel' && u.alive);
  const empireAlive = state.units.some(u => u.faction==='empire' && u.alive);
  if(!rebelAlive || !empireAlive){ finishGame(); return true; }
  return false;
}

function promptActivation(){
  if(checkFactionWiped()) return;
  const mine = state.units.filter(u => u.faction===state.activeFaction && u.alive && !u.activated);
  const otherFaction = state.activeFaction==='rebel' ? 'empire' : 'rebel';
  const theirs = state.units.filter(u => u.faction===otherFaction && u.alive && !u.activated);
  if(mine.length===0 && theirs.length===0){ endRound(); return; }
  if(mine.length===0){ state.activeFaction = otherFaction; promptActivation(); return; }
  renderBattleScreen();
  if(!isHumanControlled(state.activeFaction)){
    setTimeout(() => aiActivateOne(), 600);
  }
}

function resolvePanicCheck(u){
  if(u.immuneSuppression || u.tokens.suppression<=0) return;
  let panics = 0;
  for(let i=0;i<u.tokens.suppression;i++){ if(Math.random() < 1/3) panics++; }
  log(`${factionTag(u.faction)} ${u.name} makes a Panic Check (${u.tokens.suppression} token(s)): ${panics} panic result(s).`, '');
  if(panics >= u.courage){
    u.tokens.pinned = true;
    log(`${u.name} is <b>Pinned</b>!`, '');
  }
  u.tokens.suppression = 0;
}

function selectUnitForActivation(uid){
  const u = state.units.find(x => x.uid===uid);
  if(!u || !u.alive || u.activated || u.faction!==state.activeFaction) return;
  if(!isHumanControlled(u.faction)) return;
  state.selectedUnitId = uid;
  state.pendingAction = null;
  state.movedThisActivation = false;
  state.actedThisActivation = false;
  resolvePanicCheck(u);
  computeReachable(u);
  renderBattleScreen();
}

function computeReachable(u){
  const baseSpeed = u.speed + (u.cc_speedBonus||0);
  const speed = u.tokens.pinned ? Math.max(1, Math.floor(baseSpeed/2)) : baseSpeed;
  const visited = new Map();
  visited.set(key(u.col,u.row), 0);
  const queue = [{c:u.col,r:u.row}];
  const reachable = [];
  while(queue.length){
    const cur = queue.shift();
    const curCost = visited.get(key(cur.c,cur.r));
    if(curCost>0) reachable.push(cur);
    if(curCost>=speed) continue;
    for(const [dc,dr] of DIRS8){
      const nc=cur.c+dc, nr=cur.r+dr;
      if(nc<0||nc>=BOARD_COLS||nr<0||nr>=BOARD_ROWS) continue;
      if(state.board[nr][nc].terrain==='heavy') continue;
      if(isOccupied(nc,nr)) continue;
      const k = key(nc,nr);
      const newCost = curCost+1;
      if(!visited.has(k) || visited.get(k)>newCost){
        visited.set(k, newCost);
        queue.push({c:nc,r:nr});
      }
    }
  }
  state.reachableTiles = reachable;
}

function moveSelectedUnitTo(c,r){
  const u = getSelectedUnit();
  if(!u || state.movedThisActivation) return;
  if(!state.reachableTiles.some(t => t.c===c && t.r===r)) return;
  u.col = c; u.row = r;
  state.movedThisActivation = true;
  state.pendingAction = null;
  state.reachableTiles = [];
  log(`${factionTag(u.faction)} ${u.name} moves.`, '');
  renderBattleScreen();
}

function computeTargets(u){
  const targets = [];
  const enemies = state.units.filter(x => x.alive && x.faction!==u.faction);
  for(const e of enemies){
    const dist = chebyshev(u.col,u.row,e.col,e.row);
    if(u.atkRangeMax===1){
      if(dist===1) targets.push({ unit:e, dist, band:'melee' });
      continue;
    }
    if(dist>u.atkRangeMax) continue;
    if(!hasLOS(u.col,u.row,e.col,e.row)) continue;
    targets.push({ unit:e, dist, band: dist<=3 ? 'short' : 'medium' });
  }
  return targets;
}

function useDodge(){
  const u = getSelectedUnit();
  if(!u || state.actedThisActivation) return;
  u.tokens.dodge = true;
  state.actedThisActivation = true;
  log(`${factionTag(u.faction)} ${u.name} takes a Dodge stance.`, '');
  renderBattleScreen();
}

function useAim(){
  const u = getSelectedUnit();
  if(!u || state.actedThisActivation) return;
  u.tokens.aim = true;
  state.actedThisActivation = true;
  log(`${factionTag(u.faction)} ${u.name} takes Aim.`, '');
  renderBattleScreen();
}

function performAttack(attacker, defender){
  if(!attacker || !defender || state.actedThisActivation) return;
  const targets = computeTargets(attacker);
  const t = targets.find(x => x.unit.uid===defender.uid);
  if(!t) return;

  let diceCount = attacker.atkDice + (attacker.cc_attackBonus||0);
  if(t.band==='medium') diceCount = Math.max(1, diceCount-1);
  if(attacker.tokens.pinned) diceCount = Math.max(1, diceCount-1);
  attacker.cc_attackBonus = 0;

  let rolls = rollDice(ATTACK_FACES, diceCount);
  if(attacker.tokens.aim){
    rolls = rolls.map(f => f==='blank' ? rollDice(ATTACK_FACES,1)[0] : f);
    attacker.tokens.aim = false;
  }
  let hits = rolls.filter(f => f==='hit').length;
  const crits = rolls.filter(f => f==='crit').length;
  const surges = rolls.filter(f => f==='surge').length;
  if(attacker.surgeHit) hits += surges;

  let defDice = 1;
  const terrain = state.board[defender.row][defender.col].terrain;
  if(terrain==='light') defDice += 1;
  if(defender.tokens.dodge) defDice += 1;
  const defRolls = rollDice(DEFENSE_FACES, defDice);
  const blocks = defRolls.filter(f => f==='block').length + defRolls.filter(f => f==='surge').length;
  defender.tokens.dodge = false;

  const blocked = Math.min(blocks, hits);
  let normalDamage = Math.max(0, hits - blocked);
  normalDamage = Math.max(0, normalDamage - defender.armor);
  const totalDamage = normalDamage + crits;

  log(`${factionTag(attacker.faction)} ${attacker.name} attacks ${defender.name}: [${rolls.join(', ')}] → ${hits} hit(s), ${crits} crit(s). Defense [${defRolls.join(', ')}] → ${blocked} blocked. <b>${totalDamage} damage</b>.`, '');

  applyDamage(defender, totalDamage, attacker.faction);
  state.actedThisActivation = true;
  state.pendingAction = null;
  state.targetableUnits = [];
  renderBattleScreen();
}

function applyDamage(defender, dmg, byFaction){
  if(dmg<=0) return;
  defender.curWounds -= dmg;
  state.damageDealt[byFaction] += dmg;
  if(!defender.immuneSuppression) defender.tokens.suppression += 1;
  if(defender.curWounds<=0){
    defender.curWounds = 0;
    defender.alive = false;
    log(`💀 ${defender.name} is destroyed!`, '');
  }
}

function endActivation(){
  const u = getSelectedUnit();
  if(u) u.activated = true;
  state.selectedUnitId = null;
  state.pendingAction = null;
  state.movedThisActivation = false;
  state.actedThisActivation = false;
  state.reachableTiles = [];
  state.targetableUnits = [];
  state.activeFaction = state.activeFaction==='rebel' ? 'empire' : 'rebel';
  promptActivation();
}

function endRound(){
  for(let r=0;r<BOARD_ROWS;r++){
    for(let c=0;c<BOARD_COLS;c++){
      if(!state.board[r][c].objective) continue;
      const occ = state.units.find(u => u.alive && u.col===c && u.row===r);
      if(occ){
        state.vp[occ.faction] += 1;
        log(`${factionTag(occ.faction)} controls an objective! (+1 VP)`, '');
      }
    }
  }
  renderBattleScreen();
  if(state.round >= ROUND_LIMIT){ finishGame(); return; }
  state.round += 1;
  state.firstFactionThisRound = state.firstFactionThisRound==='rebel' ? 'empire' : 'rebel';
  startRound();
}

function finishGame(){
  if(state.gameOver) return;
  state.gameOver = true;
  const rebelAlive = state.units.some(u => u.faction==='rebel' && u.alive);
  const empireAlive = state.units.some(u => u.faction==='empire' && u.alive);
  let winner;
  if(rebelAlive && !empireAlive) winner = 'rebel';
  else if(empireAlive && !rebelAlive) winner = 'empire';
  else if(state.vp.rebel !== state.vp.empire) winner = state.vp.rebel > state.vp.empire ? 'rebel' : 'empire';
  else {
    const woundsLeft = f => state.units.filter(u => u.faction===f && u.alive).reduce((s,u) => s+u.curWounds, 0);
    const rw = woundsLeft('rebel'), ew = woundsLeft('empire');
    winner = rw===ew ? 'draw' : (rw>ew ? 'rebel' : 'empire');
  }
  showEndScreen(winner);
}

function showEndScreen(winner){
  showScreen('end');
  document.getElementById('end-title').textContent = winner==='draw' ? 'DRAW' : (labelForFaction(winner).toUpperCase() + ' VICTORIOUS');
  document.getElementById('end-summary').innerHTML = `
    <p><b>Objective Points:</b> Rebels ${state.vp.rebel} – Empire ${state.vp.empire}</p>
    <p><b>Total Damage Dealt:</b> Rebels ${state.damageDealt.rebel} – Empire ${state.damageDealt.empire}</p>
    <p><b>Rounds Played:</b> ${state.round}</p>
  `;
}

/* ============================ AI ============================ */

function pickAiMover(mine){
  const enemies = state.units.filter(u => u.faction!==mine[0].faction && u.alive);
  let best = mine[0], bestDist = Infinity;
  for(const u of mine){
    for(const e of enemies){
      const d = chebyshev(u.col,u.row,e.col,e.row);
      if(d<bestDist){ bestDist=d; best=u; }
    }
  }
  return best;
}

function pickAiMoveTile(u){
  const enemies = state.units.filter(x => x.faction!==u.faction && x.alive);
  if(enemies.length===0 || state.reachableTiles.length===0) return null;
  let best = null, bestScore = -Infinity;
  for(const t of state.reachableTiles){
    let minDist = Infinity, hasShot = false;
    for(const e of enemies){
      const d = chebyshev(t.c,t.r,e.col,e.row);
      if(d<minDist) minDist = d;
      const inRange = u.atkRangeMax===1 ? d===1 : (d<=u.atkRangeMax && hasLOS(t.c,t.r,e.col,e.row));
      if(inRange) hasShot = true;
    }
    const score = -minDist + (hasShot ? 5 : 0);
    if(score>bestScore){ bestScore=score; best=t; }
  }
  return best;
}

function aiActivateOne(){
  const faction = state.activeFaction;
  const mine = state.units.filter(u => u.faction===faction && u.alive && !u.activated);
  if(mine.length===0){ promptActivation(); return; }

  let chosen = null, chosenTargets = null;
  for(const u of mine){
    const targets = computeTargets(u);
    if(targets.length>0){ chosen = u; chosenTargets = targets; break; }
  }
  if(!chosen) chosen = pickAiMover(mine);

  resolvePanicCheck(chosen);
  computeReachable(chosen);

  if(!chosenTargets || chosenTargets.length===0){
    const moveTile = pickAiMoveTile(chosen);
    if(moveTile){
      chosen.col = moveTile.c; chosen.row = moveTile.r;
      log(`${factionTag(chosen.faction)} ${chosen.name} advances.`, '');
    }
    chosenTargets = computeTargets(chosen);
  }

  if(chosenTargets && chosenTargets.length>0){
    const best = chosenTargets.slice().sort((a,b) => a.unit.curWounds - b.unit.curWounds)[0];
    performAttack(chosen, best.unit);
  } else if(chosen.atkType==='ranged' && Math.random()<0.5){
    chosen.tokens.aim = true;
    log(`${factionTag(chosen.faction)} ${chosen.name} takes Aim.`, '');
  }

  chosen.activated = true;
  state.selectedUnitId = null;
  state.reachableTiles = [];
  state.targetableUnits = [];
  renderBattleScreen();
  setTimeout(() => {
    state.activeFaction = state.activeFaction==='rebel' ? 'empire' : 'rebel';
    promptActivation();
  }, 500);
}

/* ============================ RENDER: BATTLE ============================ */

function renderBoardBattle(){
  const boardEl = document.getElementById('board-battle');
  boardEl.innerHTML = '';
  for(let r=0;r<BOARD_ROWS;r++){
    for(let c=0;c<BOARD_COLS;c++){
      const div = makeTileDiv(c,r);
      if(state.pendingAction==='move' && state.reachableTiles.some(t => t.c===c && t.r===r)) div.classList.add('reachable');
      const occ = state.units.find(u => u.alive && u.col===c && u.row===r);
      if(occ){
        if(state.pendingAction==='attack' && state.targetableUnits.includes(occ.uid)) div.classList.add('targetable');
        div.appendChild(makeUnitTokenEl(occ));
      }
      boardEl.appendChild(div);
    }
  }
}

function mkBtn(label, fn, disabled){
  const b = document.createElement('button');
  b.className = 'act-btn';
  b.textContent = label;
  b.disabled = !!disabled;
  b.onclick = fn;
  return b;
}

function renderActionButtons(){
  const container = document.getElementById('action-buttons');
  container.innerHTML = '';
  const u = getSelectedUnit();
  if(!u) return;
  const targets = computeTargets(u);

  const moveBtn = mkBtn('Move', () => {
    state.pendingAction = 'move';
    computeReachable(u);
    renderBattleScreen();
  }, state.movedThisActivation);

  const atkBtn = mkBtn('Attack', () => {
    state.pendingAction = 'attack';
    state.targetableUnits = computeTargets(u).map(x => x.unit.uid);
    renderBattleScreen();
  }, state.actedThisActivation || targets.length===0);

  const dodgeBtn = mkBtn('Dodge', useDodge, state.actedThisActivation);
  const aimBtn = mkBtn('Aim', useAim, state.actedThisActivation);
  const endBtn = mkBtn('End Activation', endActivation, false);
  endBtn.classList.add('primary');

  [moveBtn, atkBtn, dodgeBtn, aimBtn, endBtn].forEach(b => container.appendChild(b));
}

function makeUnitCard(u){
  const card = document.createElement('div');
  card.className = 'unit-card' + (!u.alive ? ' dead' : '') + (u.uid===state.selectedUnitId ? ' is-selected' : '') + (u.activated ? ' is-activated' : '');
  const pct = u.wounds ? Math.max(0, u.curWounds/u.wounds*100) : 0;
  const woundClass = pct<=25 ? 'critical' : pct<=55 ? 'low' : '';
  card.innerHTML = `
    <div class="uc-head"><span class="uc-icon">${u.icon}</span><span class="uc-name">${u.name}</span></div>
    <div class="uc-type">${u.type}</div>
    <div class="wound-bar"><div class="wound-fill ${woundClass}" style="width:${pct}%"></div></div>
    <div class="uc-stats"><span>❤ ${u.curWounds}/${u.wounds}</span><span>🏃 ${u.speed}</span><span>🎯 ${u.atkDice}d</span><span>🛡 ${u.armor}</span></div>
  `;
  const tokensWrap = document.createElement('div');
  tokensWrap.className = 'uc-tokens';
  if(u.tokens.suppression>0) tokensWrap.innerHTML += `<span class="uc-token sup">Suppr ${u.tokens.suppression}</span>`;
  if(u.tokens.pinned) tokensWrap.innerHTML += `<span class="uc-token pin">Pinned</span>`;
  if(u.tokens.dodge) tokensWrap.innerHTML += `<span class="uc-token dodge">Dodge</span>`;
  if(u.tokens.aim) tokensWrap.innerHTML += `<span class="uc-token aim">Aim</span>`;
  card.appendChild(tokensWrap);
  if(u.alive && u.faction===state.activeFaction && !u.activated && isHumanControlled(u.faction)){
    card.onclick = () => selectUnitForActivation(u.uid);
  }
  return card;
}

function renderRoster(containerId, faction){
  const el = document.getElementById(containerId);
  el.innerHTML = `<div class="setup-label">${labelForFaction(faction)}</div>`;
  state.units.filter(u => u.faction===faction).forEach(u => el.appendChild(makeUnitCard(u)));
}

function updateTopbar(){
  document.getElementById('round-num').textContent = state.round;
  document.getElementById('round-max').textContent = ROUND_LIMIT;
  document.getElementById('vp-rebel').textContent = state.vp.rebel;
  document.getElementById('vp-empire').textContent = state.vp.empire;
  const tag = document.getElementById('active-player-tag');
  tag.textContent = state.activeFaction==='rebel' ? 'Rebels' : 'Empire';
  tag.className = 'faction-tag faction-' + state.activeFaction;
}

function renderBattleScreen(){
  updateTopbar();
  renderBoardBattle();
  renderRoster('roster-rebel', 'rebel');
  renderRoster('roster-empire', 'empire');
  renderActionButtons();
  const info = document.getElementById('action-info');
  const u = getSelectedUnit();
  if(!u){
    info.textContent = isHumanControlled(state.activeFaction)
      ? `${labelForFaction(state.activeFaction)}: select an unactivated unit to activate.`
      : `${labelForFaction(state.activeFaction)} is thinking…`;
  } else if(state.pendingAction==='move'){
    info.textContent = `Activating ${u.name}. Click a highlighted tile to move.`;
  } else if(state.pendingAction==='attack'){
    info.textContent = `Activating ${u.name}. Click a highlighted enemy to attack.`;
  } else {
    info.textContent = `Activating ${u.name}. Choose Move, Attack, Dodge, or Aim, then End Activation.`;
  }
}

/* ============================ INPUT WIRING ============================ */

function showScreen(name){
  document.querySelectorAll('.screen').forEach(s => s.classList.remove('active'));
  document.getElementById('screen-' + name).classList.add('active');
}

function onDeployBoardClick(e){
  const tile = e.target.closest('.tile');
  if(!tile) return;
  if(!tile.classList.contains('deployable')) return;
  placeSelectedUnit(+tile.dataset.c, +tile.dataset.r);
}

function onBattleBoardClick(e){
  const tokenEl = e.target.closest('.unit-token');
  if(tokenEl){
    const unit = state.units.find(x => x.uid===tokenEl.dataset.uid);
    if(!unit) return;
    if(state.pendingAction==='attack' && state.targetableUnits.includes(unit.uid)){
      performAttack(getSelectedUnit(), unit);
      return;
    }
    if(unit.alive && unit.faction===state.activeFaction && !unit.activated && isHumanControlled(unit.faction) && state.pendingAction!=='move'){
      selectUnitForActivation(unit.uid);
    }
    return;
  }
  const tileEl = e.target.closest('.tile');
  if(!tileEl) return;
  if(state.pendingAction==='move') moveSelectedUnitTo(+tileEl.dataset.c, +tileEl.dataset.r);
}

function initUI(){
  document.querySelectorAll('#mode-choice .choice-btn').forEach(btn => {
    btn.onclick = () => {
      document.querySelectorAll('#mode-choice .choice-btn').forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      state.mode = btn.dataset.mode;
      document.getElementById('faction-group').style.display = state.mode==='hotseat' ? 'none' : 'block';
    };
  });
  document.querySelectorAll('#faction-choice .choice-btn').forEach(btn => {
    btn.onclick = () => {
      document.querySelectorAll('#faction-choice .choice-btn').forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      state.playerFaction = btn.dataset.faction;
    };
  });
  document.getElementById('start-deploy-btn').onclick = () => startDeployment();
  document.getElementById('restart-btn').onclick = () => location.reload();
  document.getElementById('board-deploy').addEventListener('click', onDeployBoardClick);
  document.getElementById('board-battle').addEventListener('click', onBattleBoardClick);
}

initUI();
