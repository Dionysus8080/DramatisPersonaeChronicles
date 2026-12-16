# Persona capability model (Power Fantasy, level 10, tier 4) vs a maxed vanilla hero.
# Worth in heroes (Lanchester square law): W = sqrt( (offence+support)/ref_offence * durability/ref_durability )
# Wounds are the battle totals (Living Legend: tabletop W x 330); base ratings R are the game's own, read from
# output_log.txt ([Personae] rating: lines).
# Rating factor L = W * vanilla_hero_rating / persona_base_rating  (so rating ~= W vanilla heroes)
import math
cl=lambda p: max(5,min(95,p))/100
AOE=1.5            # enemies caught by an area spell / cone / arc on average
TGT_EFF=462        # a maxed vanilla hero's wounds (330 x (1+T20*2%)) - damage past this on one target is wasted
VEIL_UP=0.5        # share of turns Snikch spends veiled
# ---- the standard opposition aimed at one model each turn: a melee hero, a shooter, a caster (maxed vanilla)
def incoming(mres,dodge,parry,rres,magres,arm,crit_res=20):
    melee=8*cl(120-mres)*48*(1-arm)            # 4 attack actions x 2 swings, 48 a hit
    melee-= cl(dodge-50)*48*(1-arm)+cl(parry-50)*48*(1-arm)   # one dodge, one parry a turn
    ranged=2*cl(115-rres)*45*(1-arm)
    magic=2*59*cl(85-magres)                   # best mastered vanilla spell, Int 20
    return max(0,melee)+ranged+magic
def dur(w,inc,regen=0): return w/max(10,inc-regen)
REF_INC=incoming(40,100,80,40,20,0.25); REF_D=dur(TGT_EFF,REF_INC)
# reference offence: maxed vanilla melee hero, 9 OP = 4 attacks of 2 swings on one target
def swings(n,hit,dmg,crit,critdmg,tmres=40,arm=0.25,byp=0):
    p=cl(hit-tmres); a=max(0,arm-byp); per=(1-crit)*dmg*(1-a)+crit*critdmg
    return n*p*per - (cl(100-50)+cl(80-50))*per        # target dodges/parries once each
REF_O=min(swings(8,120,48,0.05,72),TGT_EFF*1.0)
P={}
# ---- Snikch: Whirl 46-54, melee% 75+40=115, crit 95%, crit x(100+115+120)%, bypass 60%; 4 swings an action, 5 actions;
#      Shadow Stab (2 OP) kills outright when veiled. Reach: his target plus a second one about half the time.
sn_hit=50*2.15; sn_crit=54*3.35
raw=swings(20,180,sn_hit,0.95,sn_crit,byp=0.6)
stab=TGT_EFF*0.95*VEIL_UP
O=min(raw,TGT_EFF*1.5)+stab*0.5
inc=incoming(250,325,235,125,25,0.30)*(VEIL_UP*0.10+(1-VEIL_UP))
P['Snikch']=dict(O=O,S=0,D=dur(990,inc),R=644)
# ---- Thanquol: arcane % = Int50*3 + 160 + 25 = 335 -> x4.35. 11 OP: Dreaded Thirteenth (5) + Scorch (4) + 2 spare.
k=4.35
d13=min(310*k,TGT_EFF)*AOE; sc=min(170*k+80,TGT_EFF)*AOE
O=(d13+sc)*0.92                                   # ~8% fails/miscasts
inc=incoming(75,150,80,45,75,0.10)*0.75           # Boneripper's Bodyguard soaks a share
P['Thanquol']=dict(O=O,S=0,D=dur(990,inc,20),R=616)
# ---- Boneripper: v279 Warpfire Cestus 42-52, melee% 105+40 surge, crit ~78%+fury, 5 swings; Rampage hits the arc.
#      Its warpfire: 6-10 on each foe he wounds, for 2 turns (refreshed, not stacked), about 90% of turns.
b_hit=47*2.45; b_crit=52*(1+1.45+1.1)
O=min(swings(5,130,b_hit,0.6,b_crit),TGT_EFF)*1.0 + min(swings(5,130,b_hit*1.3,0.6,b_crit*1.3),TGT_EFF)*(AOE-1)
O+=8*2*AOE*0.9
S=0.25*incoming(75,150,80,45,75,0.10)             # the blows he takes for Thanquol
inc=incoming(50,125,100,80,55,0.45,35)
P['Boneripper']=dict(O=O,S=S,D=dur(1650,inc,35),R=606)
# ---- Skrolk: arcane x2.85. 11 OP: Stream of Corruption (3) + Pestilence (3) + Fleshy Abundance (3) + Stench (2).
k=2.85; pr=0.85                                   # poison resisted rarely (his -40 / -30 modifiers)
stream=(70*k+50*3*pr)*AOE; pest=45*k+55*3*pr
O=stream+pest+15                                  # + censer
S=60*2 + 25*1.5*4 + 2*0.25*REF_O                  # heal 2 models, Children of Nurgle on 4 spells, Stench blunts 2 foes
inc=incoming(85,190,120,55,35,0.25)
P['Skrolk']=dict(O=O,S=S,D=dur(1155,inc,12),R=590)
# ---- Kratch: Gloomsting 90-110, range% 90+30 (+100 Overcharged, +50 Warpfire), crit ~43%, hit 95%.
#      11 OP / reload 2 SP: Overcharged (4) + Warpfire (3) + plain shot (2) a turn, each on any target in sight.
def shot(pct): return 0.95*(0.57*100*(1+pct)+0.43*110*(1+pct+1.1))
O=min(shot(2.2),TGT_EFF)+min(shot(1.7)+30,TGT_EFF)+min(shot(1.2),TGT_EFF)
O*=0.75                                           # line of sight / range not always there
S=0.15*REF_O                                      # Mark the Prey
inc=incoming(40,100,80,80,20,0.30)*0.6            # fights from range behind the pavise
P['Kratch']=dict(O=O,S=S,D=dur(660,inc),R=519)
R_REF=440
print('reference: offence %.0f/turn, survives %.1f turns'%(REF_O,REF_D))
print('%-11s %7s %7s %7s %6s %6s %6s %6s'%('','offence','support','turns','O x','D x','worth','factor'))
for n,p in P.items():
    o=(p['O']+p['S'])/REF_O; d=p['D']/REF_D; w=math.sqrt(o*d); L=w*R_REF/p['R']
    p.update(o=o,d=d,w=w,L=L)
    print('%-11s %7.0f %7.0f %7.1f %6.1f %6.1f %6.2f %6.2f'%(n,p['O'],p['S'],p['D'],o,d,w,L))
