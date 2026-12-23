// 시나리오마다 별도 난수열을 사용한다. 날짜와 UUID는 추첨에 쓰지 않는다.
function random(seed) {
    return () => {
        seed=(seed+0x6D2B79F5)>>>0
        let t=Math.imul(seed^(seed>>>15),1|seed)
        t^=t+Math.imul(t^(t>>>7),61|t)
        return ((t^(t>>>14))>>>0)/4294967296
    }
}
function choose(items,weight,rng) {
    let total=0
    for(const item of items) total+=weight(item)
    if(!(total>0)) throw Error('후보 가중치 없음')
    let draw=total*rng()
    for(const item of items) if((draw-=weight(item))<0) return item
    throw Error('추첨 범위')
}
const fmt=x=>x.toFixed(2)
function pct(k,n) {
    if(!n) return '미관측'
    const p=k/n,z=1.96,d=1+z*z/n
    const c=(p+z*z/(2*n))/d, h=z*Math.sqrt((p*(1-p)+z*z/(4*n))/n)/d
    return fmt(100*p)+'% ['+fmt(100*Math.max(0,c-h))+', '+fmt(100*Math.min(1,c+h))+']'
}
function mean(a) {
    if(!a.length) return '미관측'
    const m=a.reduce((x,y)=>x+y,0)/a.length
    if(a.length===1) return fmt(m)+' (구간 미산출)'
    const h=1.96*Math.sqrt(a.reduce((s,x)=>s+(x-m)**2,0)/(a.length-1)/a.length)
    return fmt(m)+' ['+fmt(m-h)+', '+fmt(m+h)+']'
}
function quantile(a,p) {
    if(!a.length) return '미관측'
    const sorted=[...a].sort((x,y)=>x-y)
    const i=p*(a.length-1),lo=Math.floor(i)
    return fmt(sorted[lo]+(i-lo)*(sorted[Math.ceil(i)]-sorted[lo]))
}
function table(lines,headers,data) {
    const row=cols=>'| '+cols.join(' | ')+' |'
    lines.push('',row(headers),row(headers.map(()=>'---')),...data.map(row),'')
}
module.exports={random,choose,mean,pct,quantile,table}
