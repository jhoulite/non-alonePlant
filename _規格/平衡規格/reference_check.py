"""規則參考程式（只用標準函式庫）。python3 reference_check.py：讀 slice_balance.json、跑檢查、重寫 test_cases.json。"""
import json, random, statistics as st, os
H=os.path.dirname(os.path.abspath(__file__)); B=json.load(open(H+"/slice_balance.json",encoding="utf-8")); C=B["card"]; R=B["rhythm"]
GHOST=0; TO=C["turnOrder"]; FROM={d["drawer"]:(d["first"],d["ifEmpty"]) for d in C["drawFrom"]}
# 牌用 1..18 編號，(id-1)//2 相同即為一對；0 是鬼
kind=lambda c:-1 if c==GHOST else (c-1)//2
def deal(deck):
    h={a:[] for a in TO}
    for i,c in enumerate(deck): h[C["dealOrder"][i%3]].append(c)
    return h
def strip(hand):
    n={}; [n.setdefault(kind(c),[]).append(c) for c in hand]
    return [c for c in hand if len(n[kind(c)])==1]
def ready(h): return min(map(len,h.values()))>=C["minHandAfterInitialPairs"]
def play(h, choose, leave_after=None):
    """回傳 rules（含牌的身分）與 show（演出端拿得到的事件）。"""
    h={a:list(v) for a,v in h.items()}; i=TO.index(C["firstDrawer"]); rules=[]; show=[]
    while sum(map(len,h.values()))>1:
        a=TO[i%3]; i+=1
        if not h[a]: continue
        if leave_after is not None and len(rules)>=leave_after:
            show.append({"type":"dissolved"}); return rules,show,None,h
        t=next(x for x in FROM[a] if h[x]); c=choose(a,t,h[t]); h[t].remove(c)
        mate=[x for x in h[a] if kind(x)==kind(c)]; m=bool(mate)
        if m: h[a].remove(mate[0])
        else: h[a].append(c)
        rules.append({"drawer":a,"target":t,"card":c,"matched":m})
        show.append({"type":"draw","drawer":a,"target":t,"matched":m,"pairKind":kind(c) if m else -1})
        assert len(rules)<B["check"]["watchdogDraws"]
    loser=next(a for a in TO if h[a]); assert h[loser]==[GHOST]
    show.append({"type":"end","loser":loser}); return rules,show,loser,h
def bait_index(rng, count, raised):
    """回傳抽第幾張。只收張數和抬第幾張（-1＝沒抬），不收牌。兩個亂數每次都用掉。"""
    roll=rng.random(); i=rng.randrange(count)
    return raised if raised>=0 and roll<C["bait"]["chance"] else i
def fresh(rng):
    for k in range(C["maxRedeals"]):
        d=list(range(19)); rng.shuffle(d); h={a:strip(v) for a,v in deal(d).items()}
        if ready(h): return d,h,k
    raise RuntimeError("重發太多次")
def judge(presses):
    """presses：每輪一個清單，秒數從『回應第一拍』起算。"""
    beat=60/R["bpm"]; hist=[]; out=[]; demo=R["demoRounds"]
    n=R["easyAfterZeroHitRounds"]
    for r,rd in enumerate(R["rounds"]):
        if r<demo: out.append({"beats":rd["beats"],"hits":0,"targets":0}); continue   # 示範輪：不計時、不算香氣、不算進「變簡單」
        beats=R["easyBeats"] if len(hist)>=n and not any(hist[-n:]) else rd["beats"]
        left=[b*beat for b in beats]; hits=0
        for p in sorted(presses[r]):
            p-=R["inputLatencyOffsetSec"]
            if left:
                t=min(left,key=lambda x:abs(x-p))
                if abs(t-p)<=R["hitWindowSec"]+1e-6: left.remove(t); hits+=1
        hist.append(hits); out.append({"beats":beats,"hits":hits,"targets":len(beats)})
    f=sum(x["hits"] for x in out)/sum(x["targets"] for x in out)
    return {"rounds":out,"aroma":round(R["aromaBase"]+(R["aromaMax"]-R["aromaBase"])*f,4),"cooked":True}
if __name__=="__main__":
    for t in C["timing"]: assert abs(sum(v for k,v in t.items() if k not in("actor","total"))-t["total"])<1e-9
    assert sum(B["beatTargetsSec"])==585
    rng=random.Random(20261225); N=B["check"]["autoGames"]*4; lose={a:0 for a in TO}; dr=[];me=[];red=[];still=0;wait=[]
    for _ in range(N):
        d,h,k=fresh(rng); assert sorted(map(len,deal(d).values()))==[6,6,7] and len(deal(d)["stranger"])==7
        ru,sh,l,_h=play(h,lambda a,t,x:rng.choice(x)); lose[l]+=1; dr.append(len(ru)); red.append(k)
        me.append(sum(x["drawer"]=="player" for x in ru)); still+=not any(x["card"]==GHOST for x in ru)
        ghost=[s for x,s in zip(ru,sh) if x["card"]==GHOST]; assert all(s["matched"] is False and s["pairKind"]==-1 for s in ghost)
    dr.sort(); print("局數",N,"輸率",{a:round(v/N,3) for a,v in lose.items()},"抽牌 中位/10%/90%/最多",st.median(dr),dr[N//10],dr[N*9//10],dr[-1],"玩家抽",st.median(me),"最少",min(me),"鬼沒動",round(still/N,3),"平均重發",round(st.mean(red),2))
    assert all(B["check"]["loseRateMin"]<=v/N<=B["check"]["loseRateMax"] for v in lose.values())
    M=N; w=0
    for _ in range(M):   # 玩家有鬼就抬鬼；只有爺爺會上當
        _,h,_=fresh(rng)
        def pick(a,t,x):
            if a==C["bait"]["actor"] and t=="player": return x[bait_index(rng,len(x),x.index(GHOST) if GHOST in x else -1)]
            return rng.choice(x)
        w+=play(h,pick)[2]=="player"
    print("有鬼就抬鬼，玩家輸率",round(w/M,3)); assert B["check"]["baitLoseRateMin"]<=w/M<=B["check"]["baitLoseRateMax"]
    for n in (6,4,2):
        q=sum(bait_index(rng,n,0)==0 for _ in range(100000))/1e5; e=.15+.85/n; print("手牌",n,"抽到抬高那張",round(q,3),"理論",round(e,3)); assert abs(q-e)<.01
    # 固定案例
    cases=[]
    def case(name,hands,cards,leave=-1):
        it=iter(cards)
        def ch(a,t,x):
            c=next(it); assert c in x,(name,c,x); return c
        ru,sh,l,_=play(hands,ch,None if leave<0 else leave); assert next(it,None) is None,name
        cases.append({"name":name,"hands":[{"actor":a,"cards":hands[a]} for a in TO],"drawCards":cards,"leaveAfterDraws":leave,
          "expectedDraws":ru,"expectedLoser":l or "","ghostRevealed":l is not None})
    T=lambda s,g,p:{"stranger":s,"grandpa":g,"player":p}
    case("normal_player_loses",T([1,3],[2,5],[0,4,6]),[2,6,3])
    case("ghost_never_moves_stranger_loses",T([0,1],[2,3],[4]),[2,4])
    case("skip_empty_drawer",T([1,3],[2],[0,4]),[2,3])
    case("skip_empty_target_ghost_back_and_forth",T([1],[0,2],[]),[0,0,0,1])
    case("leave_mid_game",T([1,3],[2,5],[0,4,6]),[2],1)
    case("leave_before_first_draw",T([1,3],[2,5],[0,4,6]),[],0)
    b=60/R["bpm"]; perfect=[[x*b for x in r["beats"]] for r in R["rounds"]]
    rc=[]
    for n,p in {"none":[[]]*5,"perfect":perfect,"edge_inside_0.25":[[x+.25 for x in r] for r in perfect],"edge_outside_0.26":[[x+.26 for x in r] for r in perfect],
      "early_0.25":[[x-.25 for x in r] for r in perfect],"mash_every_0.1":[[i*.1 for i in range(30)]]*5,"zero_then_recover":[[],[],[],[0,1.5],perfect[4]],"double_press_counts_once":[[],[0,.05]]+[[]]*3,"demo_only_no_aroma":[[0,1.5]]+[[]]*4,"demo_not_counted_for_easy":[[],[],perfect[2],[],[]]}.items():
        rc.append({"name":n,"presses":[{"times":[round(v,4) for v in x]} for x in p],"expected":judge(p)})
    dc=[]
    for want in (True,False):
        while True:
            d=list(range(19)); rng.shuffle(d); h={a:strip(v) for a,v in deal(d).items()}
            if ready(h)==want: break
        dc.append({"deck":d,"afterPairs":[{"actor":a,"cards":h[a]} for a in TO],"needRedeal":not want})
    json.dump({"note":"0=鬼；1..18 中 (id-1)/2 整數相同為一對。actor 順序同 turnOrder。hands 是丟完開局對子後的手牌，測試用，不受至少 3 張限制。","dealCases":dc,"cardCases":cases,"rhythmCases":rc},open(H+"/test_cases.json","w",encoding="utf-8"),ensure_ascii=False,indent=1)
    for c in cases: print(c["name"],[(x["drawer"][0],x["target"][0],x["card"],x["matched"]) for x in c["expectedDraws"]],"輸:",c["expectedLoser"])
    for c in rc: print(c["name"],[x["hits"] for x in c["expected"]["rounds"]],[x["beats"] for x in c["expected"]["rounds"]],c["expected"]["aroma"])
