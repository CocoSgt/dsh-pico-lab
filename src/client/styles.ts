// DSH's own black-and-white look: everything from --dsw-alias-* variables, no theme colour of our own.
export const CSS = `
.plb,.plb-over{--bg:var(--dsw-alias-bg-base,#fff);--pop:var(--dsw-alias-bg-layer-2,#fff);--ink:var(--dsw-alias-label-primary,#0f1115);--mut:var(--dsw-alias-label-secondary,#61666b);--dim:var(--dsw-alias-label-tertiary,#81858c);--line:var(--dsw-alias-border-l2,#0000001a);--hair:var(--dsw-alias-border-l1,#0000000a);--hov:var(--dsw-alias-interactive-bg-hover,#2631480f);--fill:color-mix(in srgb,var(--ink) 5%,transparent);--solid:var(--dsw-alias-button-primary-fill,#0f1115);--on:var(--dsw-alias-label-primary-foreground,#fff);--bad:var(--dsw-alias-state-error-primary,#ec1313);--good:var(--dsw-alias-state-success-primary,#1a9a4b);--warn:var(--dsw-alias-state-warning-primary,#c27700);background:var(--bg);color:var(--ink)}
.plb{height:100%;min-height:0;display:flex;overflow:hidden;font-size:14px;line-height:1.55;container-type:inline-size}
.plb *{box-sizing:border-box}.plb :is(p,h1,h2,h3,h4,ul){margin:0}.plb :is(h1,h2,h3,h4){font:inherit}.plb ul{padding:0;list-style:none}
.plb :is(button,input){font:inherit;color:inherit}.plb button{border:0;background:none;padding:0;cursor:pointer;text-align:inherit}.plb button:disabled{cursor:default;opacity:.35}
.plb :is(button,input,a):focus-visible{outline:2px solid var(--ink);outline-offset:2px}
.plb svg{flex:none}.plb .grow{flex:1;min-width:0}.plb .row{display:flex;align-items:center;gap:10px}.plb .mut{color:var(--mut)}.plb .small{font-size:12.500px}.plb .tiny{font-size:11.500px;color:var(--dim);margin-top:auto;padding:12px 10px 4px;word-break:break-all}.plb .center{text-align:center}
.plb .err{color:var(--bad);font-size:13px;margin-top:8px}
.plb .text{display:inline-flex;align-items:center;gap:6px;color:var(--mut);padding:5px 8px;border-radius:8px;white-space:nowrap;font-size:13px}.plb .text:hover{color:var(--ink);background:var(--hov)}
.plb .solid{display:inline-flex;align-items:center;justify-content:center;gap:6px;background:var(--solid);color:var(--on);border-radius:999px;padding:0 16px;height:34px;white-space:nowrap}.plb .solid:hover:not(:disabled){opacity:.86}
.plb .line{display:inline-flex;align-items:center;gap:6px;border:1px solid var(--line);border-radius:999px;padding:0 14px;height:34px;white-space:nowrap}.plb .line:hover:not(:disabled){background:var(--hov)}.plb .line.small{height:28px;padding:0 12px;font-size:13px}
.plb .icon{width:30px;height:30px;border-radius:50%;display:inline-grid;place-items:center;color:var(--mut);flex:none}.plb button.icon:hover{background:var(--hov);color:var(--ink)}.plb .icon.small{width:24px;height:24px}
.plb .seg{display:flex;flex-wrap:wrap;gap:2px;padding:3px;border-radius:10px;background:var(--fill)}.plb .seg button{flex:1;text-align:center;border-radius:8px;padding:6px 10px;color:var(--mut);white-space:nowrap}.plb .seg .on{background:var(--pop);color:var(--ink);box-shadow:0 1px 3px #0000001f}
.plb .spin{display:inline-block;vertical-align:-2px;width:13px;height:13px;border-radius:50%;border:2px solid currentColor;border-right-color:transparent;animation:plb-r .8s linear infinite;margin-right:4px}@keyframes plb-r{to{transform:rotate(1turn)}}
.plb [data-tip]{position:relative}.plb [data-tip]:hover::after{content:attr(data-tip);position:absolute;left:50%;bottom:calc(100% + 6px);transform:translateX(-50%);width:max-content;max-width:280px;white-space:normal;background:var(--solid);color:var(--on);font-size:12px;line-height:1.45;padding:6px 9px;border-radius:8px;z-index:20;pointer-events:none;text-align:left}

.plb-side{flex:none;width:232px;display:flex;flex-direction:column;gap:2px;padding:14px 10px;padding-top:max(14px,var(--dsh-frame-chrome-top,0px));border-right:1px solid var(--hair);overflow:auto}
.plb-side .brand{display:flex;align-items:center;gap:8px;padding:6px 10px 14px;font-size:16px}
.plb-side h4{font-size:12px;color:var(--dim);padding:14px 10px 4px}
.plb-side .nav{display:flex;align-items:center;gap:8px;padding:8px 10px;border-radius:10px;color:var(--mut)}.plb-side .nav:hover{background:var(--hov);color:var(--ink)}.plb-side .nav.on{background:var(--fill);color:var(--ink)}
.plb-side .nav em{font-style:normal;font-size:12px;color:var(--good);display:inline-flex}.plb-side .nav em.warn{color:var(--warn)}
.plb-side .world b{display:block;font-weight:500;color:var(--ink);white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.plb-side .world small{display:block;font-size:12px;color:var(--dim)}
.plb-main{flex:1;min-width:0;overflow:auto;padding:22px 28px 40px;padding-top:max(22px,var(--dsh-frame-chrome-top,0px));padding-right:max(28px,var(--dsh-frame-trailing-clearance,0px));display:flex;flex-direction:column;gap:14px}
.plb-main>*{width:100%;max-width:920px;margin-left:auto;margin-right:auto}
.plb-main.solo{justify-content:center;padding-bottom:10vh}.plb-main.solo>*{max-width:640px}
.plb .narrow-only{display:none}
@container (max-width:720px){.plb-side{display:none}.plb:not(.picked) .plb-side{display:flex;width:100%}.plb:not(.picked) .plb-main{display:none}.plb .narrow-only{display:inline-grid}}
html[data-platform='darwin'] .plb-side .brand{-webkit-app-region:drag}

.plb .card{background:var(--pop);border:1px solid var(--line);border-radius:18px;padding:18px 20px;display:flex;flex-direction:column;gap:10px}
.plb .card h2{font-size:15px;font-weight:600}.plb .card h2:not(:first-child){margin-top:8px}.plb h1.title{font-size:22px;font-weight:600;letter-spacing:-.01em}
.plb .hero{display:flex;flex-direction:column;gap:12px}.plb .hero h1{font-size:26px;font-weight:600;text-align:center;letter-spacing:-.01em}
.plb .hero .form{margin-top:14px}
.plb .acts{display:flex;flex-wrap:wrap;align-items:center;gap:8px;margin-top:4px}
.plb .sure{display:inline-flex;align-items:center;gap:8px;padding:4px 4px 4px 12px;border-radius:999px;background:var(--fill);font-size:13px}
.plb .form{display:grid;grid-template-columns:1fr 1fr;gap:12px 16px}.plb .form label,.plb .form .lab{display:flex;flex-direction:column;gap:5px}.plb .form .lab{grid-column:1/-1}
.plb .form span{font-size:12.500px;color:var(--mut)}.plb .form small{font-size:11.500px;color:var(--dim)}
.plb .form input{height:38px;border:1px solid var(--line);border-radius:10px;background:var(--bg);padding:0 12px;outline:0}.plb .form input:focus{border-color:color-mix(in srgb,var(--ink) 40%,transparent)}
@container (max-width:560px){.plb .form{grid-template-columns:1fr}}

.plb .deps li{display:flex;align-items:flex-start;gap:12px;padding:10px 0;border-top:1px solid var(--hair)}.plb .deps li:first-child{border-top:0}
.plb .deps b{display:block;font-weight:500}.plb .deps small{display:block;color:var(--dim);font-size:12.500px;word-break:break-all}
.plb .deps .dot{width:20px;height:20px;border-radius:50%;flex:none;display:grid;place-items:center;margin-top:1px;border:1.5px solid var(--line)}
.plb .deps .ok .dot{background:var(--good);border-color:var(--good);color:#fff}.plb .deps .miss .dot{border-color:var(--warn)}
.plb .manual{display:flex;align-items:flex-start;gap:8px;margin-top:6px;padding:8px 10px;border-radius:10px;background:var(--fill);font-size:12.500px;color:var(--mut);word-break:break-all}.plb .manual span{flex:1}

.plb .chips{display:flex;flex-wrap:wrap;gap:6px}.plb .chip{display:inline-flex;align-items:center;gap:5px;font-size:12.500px;padding:3px 10px;border-radius:999px;background:var(--fill);color:var(--mut)}
.plb .chip.good{color:var(--good);background:color-mix(in srgb,var(--good) 10%,transparent)}.plb .chip.warn{color:var(--warn);background:color-mix(in srgb,var(--warn) 12%,transparent)}
.plb .tabs{display:flex;gap:18px;padding:4px 4px 0}.plb .tabs button{font-size:15px;color:var(--dim);padding:4px 0}.plb .tabs button:hover{color:var(--ink)}.plb .tabs .on{color:var(--ink);font-weight:600}

.plb .job{border-radius:12px;background:var(--fill);padding:10px 12px;display:flex;flex-direction:column;gap:6px;margin-top:4px}.plb .job .state{font-size:12.500px;color:var(--mut)}.plb .job.failed .state{color:var(--bad)}.plb .job.done .state{color:var(--good)}
.plb .job pre{margin:0;max-height:220px;overflow:auto;font:11.500px/1.5 ui-monospace,SFMono-Regular,Menlo,monospace;color:var(--mut);white-space:pre-wrap;word-break:break-all}

.plb .shots{display:grid;grid-template-columns:repeat(auto-fill,minmax(190px,1fr));gap:10px}
.plb .shots button{display:flex;flex-direction:column;gap:4px;border-radius:10px;overflow:hidden}.plb .shots img{width:100%;aspect-ratio:2/1;object-fit:cover;border-radius:10px;background:#05070d;display:block;filter:brightness(1.9) saturate(1.1)}.plb .shots button:hover img{outline:2px solid var(--ink);outline-offset:-2px}
.plb .shots span{font-size:12px;color:var(--mut);white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.plb .lightbox{position:fixed;inset:0;z-index:50;background:#000000f5;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:12px;padding:40px}
.plb .lightbox img{max-width:100%;max-height:calc(100% - 60px);object-fit:contain;border-radius:8px}
.plb .lb-bar{display:flex;align-items:center;gap:10px;color:#fff;font-size:13px}.plb .lb-bar .icon{color:#fff}.plb .lb-bar .icon:hover{background:#ffffff22}

.plb .lines>div{display:flex;flex-direction:column;gap:2px;margin-bottom:12px}.plb .lines h3{font-size:13px;font-weight:600;color:var(--mut);padding:4px 0}
.plb .line-row{display:flex;align-items:center;gap:8px;padding:4px 2px;border-radius:8px}.plb .line-row:hover{background:var(--hov)}.plb .line-row.mute{color:var(--mut)}
.plb .line-row code{font:11.500px ui-monospace,Menlo,monospace;color:var(--dim)}
.plb .kind{font-size:11.500px;padding:1px 7px;border-radius:999px;background:var(--fill);color:var(--mut);flex:none}.plb .kind.k-示{color:var(--warn);background:color-mix(in srgb,var(--warn) 12%,transparent)}
.plb .problems li{color:var(--bad);font-size:12.500px;white-space:pre-wrap;padding:3px 0}
.plb .quote{position:relative;padding:12px 14px;border-radius:12px;background:var(--fill);display:flex;flex-direction:column;gap:6px}.plb .quote>button{align-self:flex-end}
.plb .quote pre{margin:0;white-space:pre-wrap;font:12.500px/1.6 inherit;color:var(--mut);max-height:180px;overflow:auto}

.plb-over{position:absolute;inset:0;top:var(--dsh-frame-chrome-top,0px);z-index:1}
.plb-side-btn{display:flex;align-items:center;gap:8px;border:0;background:none;cursor:pointer;color:var(--dsw-alias-label-primary,#0f1115);font:inherit;font-size:14px}.plb-side-btn.wide{width:calc(100% - 4px);height:34px;margin:4px 2px 0;padding:6px;border-radius:12px}.plb-side-btn.wide svg{margin:0 2px}.plb-side-btn.rail{justify-content:center;width:36px;height:36px;margin:8px 0 0;padding:0;border-radius:12px}.plb-side-btn:hover,.plb-side-btn.here{background:var(--dsw-alias-interactive-bg-hover,#2631480f)}.plb-side-btn svg{flex:none}
`
