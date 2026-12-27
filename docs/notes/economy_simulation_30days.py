"""30 天經濟模擬。單位 V：T1 物資一件 = 10 V；T1 時「前 15 分鐘」收益 = 100 V。
只用標準函式庫。執行：python3 經濟模擬_30天.py   改 P 裡的參數即可重算。"""
import random, statistics as st

# 預設值仍是第一輪模擬的設定，和筆記現在的建議不同（未改，以免動到已記錄的結果）：
#   fest_bonus=0.5（建議 0.10–0.15）；progress="hours"（建議 "points"）；長玩每天 8 局（偏高，待修正）。
# 標「歷史」的段落用的是已被取代的押注前提，只供對照。現行押注看 K 段。
P = dict(
    days=30, core=100, mid_rate=2.0, late_rate=40/75,      # 0-15 / 15-45 / 45-120 分鐘的收益
    tier_hours=[0, 6, 15, 32, 60], tier_mult=[1, 1.7, 2.9, 4.9, 8.4],
    swing=0.20, regions=5, trip_min=10, cargo=12, markup=0.10,   # 行情、跑商
    fest_every=10, fest_bonus=0.5,                           # 節慶訂單
    progress="hours",                                        # hours＝看時數；points＝看進度收益
    consume=0.30, goal_days=3, goals_per_tier=4,             # 日常消耗、擴建目標
)
TYPES = {  # 上線機率, 分鐘, 每次桌遊局數
    "短玩 15分×週3": (3/7, 15, 1),
    "一般 45分×週5": (5/7, 45, 2),
    "長玩 2小時×每天": (1.0, 120, 8),
}

def tier(h, p):
    return max(i for i, x in enumerate(p["tier_hours"]) if h >= x)

def home(minutes, p):
    return p["core"]*min(minutes, 15)/15 + p["mid_rate"]*max(0, min(minutes, 45)-15) + p["late_rate"]*max(0, minutes-45)

def best_trip(p, rng, fest=False):
    """看得到各地行情後挑最好的一趟；回傳 T1 單位利潤。"""
    buy = 1 + rng.uniform(-p["swing"], p["swing"])
    sell = max(1 + rng.uniform(-p["swing"], p["swing"]) for _ in range(p["regions"]-1)) * (1+p["markup"])
    if fest: sell *= 1+p["fest_bonus"]
    return p["cargo"]*10*(sell-buy)

def economy(p, n=1500, seed=1, trade=True):
    out = {}
    for name, (prob, mins, _) in TYPES.items():
        rng = random.Random(seed); T=[]; stock=[]; tot=[]; goals=[]; share=[]
        for _ in range(n):
            h=s=inc=tr=0.0; g=[0]*5
            for d in range(1, p["days"]+1):
                if rng.random() > prob: continue
                t=tier(h,p); k=p["tier_mult"][t]; x=home(mins,p)
                if trade and mins >= 45:
                    v = best_trip(p, rng, d % p["fest_every"]==0)
                    rate = p["mid_rate"] if mins <= 45 else p["late_rate"]   # 長玩者拿最不值錢的時間跑商
                    gain = v - rate*p["trip_min"]
                    if gain > 0: x += gain; tr += v*k
                inc += x*k; s += x*k*(1-p["consume"]); h += mins/60 if p["progress"]=="hours" else home(mins,p)/160*0.75
                cost = p["goal_days"]*160*p["tier_mult"][t]*(1-p["consume"])
                while g[t] < p["goals_per_tier"] and s >= cost: s-=cost; g[t]+=1
            k=p["tier_mult"][tier(h,p)]
            T.append(tier(h,p)+1); stock.append(s/(home(mins,p)*k)); tot.append(inc); goals.append(sum(g)); share.append(tr/inc if inc else 0)
        out[name]=(st.mean(T), st.median(goals), st.median(stock), st.median(tot), st.mean(share))
    return out

def bets(p, name, stake, cap, seats=2, skill=0.0, mode="winner", n=6000, seed=2, games=None, meal=0.0, weekdays=None):
    """押注固定在『對手中較低階的人』的 T1 等值，所以這裡不乘階級。
    stake/cap = 占前 15 分鐘收益的比例；skill = 勝率高於平均多少；mode: winner / pot。
    meal = 每局後，全桌每人從共同鍋吃回幾 V（以押注額的比例計；平分時 = 1/seats）。"""
    prob, mins, g = TYPES[name]; g = games or g
    rng=random.Random(seed); S=stake*p["core"]; C=cap*p["core"] if cap else 1e18
    day_inc=home(mins,p); worst=[]; net=[]; stops=play=0; streak5=0
    for _ in range(n):
        tot=0; w=0; run=0; hit=False; start=rng.randrange(7)
        for d in range(p["days"]):
            if weekdays and (start+d)%7 not in weekdays: continue   # 只在節慶日押注
            if rng.random()>prob: continue
            today=0; eaten=0; play+=1
            for _ in range(g):
                if today - S < -C - 1e-9: stops+=1; break
                if rng.random() < 1/seats+skill:
                    today += S*(seats-1) if mode=="winner" else 0; run=0
                else: today -= S; run+=1; hit |= run>=5
                if mode=="pot": eaten += meal*S
            today+=eaten; tot+=today; w=min(w,today)
        worst.append(-w/day_inc); net.append(tot/day_inc); streak5+=hit
    net.sort(); worst.sort(); q=lambda a,x:a[int(x*(len(a)-1))]
    return dict(worst50=q(worst,.5), worst95=q(worst,.95), net5=q(net,.05), net50=q(net,.5), net95=q(net,.95),
                bad=sum(x<=-1 for x in net)/n, stop=stops/play, streak=streak5/n)

if __name__ == "__main__":
    rng=random.Random(9)
    print("A. 跑商一趟利潤（T1）；在家採 10 分鐘 = 20 V")
    for m in (0,.05,.1,.15,.2,.3,.5):
        q={**P,"markup":m}; a=[best_trip(q,rng) for _ in range(40000)]
        print(f"  外地加價{m:4.0%} 平均{st.mean(a):6.1f}  ={st.mean(a)/20:4.2f}倍  不值得出門{sum(x<20 for x in a)/len(a):4.0%}  節慶{st.mean(best_trip(q,rng,True) for _ in range(20000))/20:4.2f}倍")
    print("B. 只運鹽油（單價3V）:", [round(st.mean(best_trip({**P,'markup':m},rng) for _ in range(20000))*.3/20,2) for m in (.1,.3,.5)], "倍（加價10/30/50%）")
    print("   餐桌完整度：一趟帶3種×4份，供4餐，餐占前15分鐘的40%")
    for b in (.03,.05,.08,.10): print(f"   每種+{b:.0%}: {4*3*b*40/20:4.2f}倍")
    print("C. 30天  平均階級 / 完成擴建 / 剩餘存量(天) / 總收益 / 跑商占比")
    for tr in (False,True):
        for k,v in economy(P,trade=tr).items(): print("  跑商" if tr else "  不跑商",k,"%.1f / %d / %.1f / %d / %.0f%%"%(v[0],v[1],v[2],v[3],100*v[4]))
    print("F. 進度改看收益（points；一般玩家的速度不變）")
    q={**P,"progress":"points"}
    for k,v in economy(q).items(): print("  30天",k,"平均階級%.1f / 擴建%d / 存量%.1f天"%v[:3])
    for nm,(pr,mi,_) in TYPES.items():
        for lab,per in (("時數",mi/60),("收益",home(mi,P)/160*.75)): print("  ",nm,lab,"到T2/T5週數: %.1f / %.0f"%(6/per/pr/7,60/per/pr/7))
    print("G. 敏感度：跑商倍率（在家=1）")
    for sw in (.1,.2,.3):
        for m in (.1,.2): print(f"   波動±{sw:.0%} 加價{m:.0%}: {st.mean(best_trip({**P,'swing':sw,'markup':m},rng) for _ in range(30000))/20:.2f}")
    print("   不看行情、隨便挑地點:",round(12*10*.1/20,2))
    for c in (8,12,16): print(f"   貨艙{c}: {st.mean(best_trip({**P,'cargo':c},rng) for _ in range(30000))/20:.2f}")
    for f in (.1,.15,.2,.5): print(f"   節慶加成{f:.0%}: {st.mean(best_trip({**P,'fest_bonus':f},rng,True) for _ in range(30000))/20:.2f}")
    # 【歷史】每天可押、贏家拿走
    print("D. 押注（兩人、贏家拿走、運氣各半）以『當天收益』為單位")
    for nm in TYPES:
        for s,c in ((.05,None),(.05,.15),(.10,None),(.10,.20),(.25,None),(.5,None)):
            r=bets(P,nm,s,c); print(" ",nm,f"押{s:.0%} 上限{c}", {k:round(v,2) for k,v in r.items()})
    # 【歷史】每天可押的變化
    print("E. 變化（長玩）")
    n="長玩 2小時×每天"
    for lab,kw in {"四人桌贏家全拿":dict(seats=4),"勝率55%":dict(skill=.05),"勝率45%":dict(skill=-.05),"勝率40%":dict(skill=-.1),"共同鍋":dict(mode="pot")}.items():
        for s,c in ((.05,.15),(.10,.20)): print(" ",lab,s,c,{k:round(v,2) for k,v in bets(P,n,s,c,**kw).items()})
    # 【歷史】每天可押、押 5%、停損 15%
    print("H. 共同鍋加成（押5%、停損15%；0.5 = 兩人平分）")
    for nm in TYPES:
        for me in (0,.25,.5,.75):
            for sk in (0,-.1):
                r=bets(P,nm,.05,.15,mode="pot",meal=me,skill=sk); print(" ",nm,f"吃回{me} 勝率{.5+sk:.0%}",{k:round(v,2) for k,v in r.items() if k in("worst50","net5","net50","net95","bad")})
    # 【歷史】每週五、六都是節慶局
    print("I. 節慶局：只有週五(4)、週六(5) 押注；共同鍋兩人平分")
    for nm in TYPES:
        for st_,c in ((.05,.15),(.10,.30),(.15,.45),(.20,.60),(.30,.90)):
            for sk in (0,-.1):
                r=bets(P,nm,st_,c,mode="pot",meal=.5,skill=sk,weekdays=(4,5)); print(" ",nm,f"押{st_:.0%}/停損{c:.0%} 勝率{.5+sk:.0%}",{k:round(v,2) for k,v in r.items() if k in("worst50","worst95","net5","net50","bad","stop")})
    # 【歷史】每週五、六、每晚限局數
    print("J. 節慶局改用『每晚最多押 N 局』取代停損；共同鍋兩人平分")
    for nm,(_,_,g) in TYPES.items():
        for N in (3,5):
            for st_ in (.05,.10,.15,.20,.30):
                for sk in (0,-.1):
                    r=bets(P,nm,st_,None,mode="pot",meal=.5,skill=sk,weekdays=(4,5),games=min(g,N)); print(" ",nm,f"最多{N}局 押{st_:.0%} 勝率{.5+sk:.0%}",{k:round(v,2) for k,v in r.items() if k in("worst95","net5","net50","bad")})
    print("K. 節慶局每月一次：每人每次節慶最多押 N 局；共同鍋兩人平分（直接計算，不用抽樣）")
    for N in (3,5):
        for st_ in (.15,.20,.30,.40,.50):
            m=N*st_*P["core"]/2      # 每局輸：放進 1 份、吃回半份；贏：多吃半份
            print(f"   最多{N}局 押{st_:.0%} 全輸少掉: 短玩{m/home(15,P):.2f} 一般{m/home(45,P):.2f} 長玩{m/home(120,P):.2f} 天；全輸機率 勝率50%:{.5**N:.0%} 勝率40%:{.6**N:.0%}")
    print("   每局押30%、3局全輸，依分食人數（inf = 完全沒吃回）")
    for eat in (2,3,4,float("inf")):
        m=3*.30*P["core"]*(1-1/eat); print("   ",eat,"人:"," ".join(f"{m/home(x,P):.4f}" for x in (15,45,120)),f"短玩1局 {m/3/home(15,P):.3f}")
    for nm,(pr,_,_) in TYPES.items(): print("  ",nm,f"錯過整次節慶：只開一天{1-pr:.0%}、開週五六兩天{(1-pr)**2:.0%}")
