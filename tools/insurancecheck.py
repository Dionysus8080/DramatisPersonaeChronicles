# v220: every Persona has its own "insurance" texts: the shrugged-off-injury popup and the gear-carried-off combat line.
import re, sys, json, os
helper, loc = sys.argv[1:3]
keys = re.findall(r'new PersonaDef\("([a-z_]+)"', open(os.path.join(helper, 'Persona.cs')).read())
paid = set(re.findall(r'case "([a-z_]+)": return', open(os.path.join(helper, 'PersonaInjury.cs')).read()))
texts = json.load(open(os.path.join(loc, 'personae_en.txt'), encoding='utf-8'))
bad = []
for k in keys:
    if k not in paid: bad.append(k + ': no LootPaid line (helper/PersonaInjury.cs)')
    for t in ('persona_saved_title_', 'persona_saved_desc_'):
        if t + k not in texts: bad.append(k + ': no ' + t + k + ' (personae_en.txt)')
look = open(os.path.join(helper, 'Persona.cs')).read()
look = look[look.index('PERSONA_LOOK'):]
ids = dict((k, i) for i, k in re.findall(r'\{ (\d+), new PersonaDef\("([a-z_]+)"', open(os.path.join(helper, 'Persona.cs')).read()))
for k in keys:   # v223: every Persona has his own look (AI and hideout preset) and its preset name
    if '{ %s, "' % ids.get(k, '?') not in look: bad.append(k + ': no PERSONA_LOOK entry (helper/Persona.cs)')
    if 'hideout_custom_color_preset_ska_%s_own_look' % k not in texts: bad.append(k + ': no own-look preset name (personae_en.txt)')
walk = re.search(r'SHADOW_WALKERS = \{([^}]*)\}', open(os.path.join(helper, 'VeilSight.cs')).read())
for k in re.findall(r'"([a-z_]+)"', walk.group(1) if walk else ''):   # v229: every shadow-walker spots in his own words
    if 'persona_darkeye_' + k not in texts: bad.append(k + ': shadow-walker without persona_darkeye_' + k + ' (personae_en.txt)')
chron = json.load(open(os.path.join(loc, 'chronicle_en.txt'), encoding='utf-8'))
for k in keys + ['default']:   # v301: the vanilla heroes' chronicle - every Persona met, downed or survived in its own words
    for base in ('vfelled', 'vscar', 'vmark', 'vstood'):
        if 'chr_%s_%s_1' % (base, k) not in chron: bad.append(k + ': no chr_%s_%s_1 (chronicle_en.txt)' % (base, k))
    if 'chr_vmark_title_' + k not in chron: bad.append(k + ': no chr_vmark_title_' + k + ' (chronicle_en.txt)')
for a in keys:   # v301: Persona against Persona - a pair without its own lines falls back to the general ones (a note, not a stop)
    for b in keys:
        if a == b: continue
        for base in ('ppdown', 'ppscar'):
            if 'chr_%s_%s_%s_1' % (base, a, b) not in chron: print('note: no chr_%s_%s_%s_1 (falls back to the general line)' % (base, a, b))
for b in bad: print('INSURANCE MISSING  ' + b)
if bad: sys.exit(1)
print('insurance check: all %d Personae have their own popup, gear line, own look and vanilla-hero chronicle' % len(keys))
