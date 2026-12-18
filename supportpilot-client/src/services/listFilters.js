// Only supported list fields are hydrated; API authorization/validation remains authoritative.
export function initialListFilters(defaults,search=typeof window==='undefined'?'':window.location.search){
 const query=new URLSearchParams(search);return Object.fromEntries(Object.entries(defaults).map(([key,value])=>[key,query.has(key)?typeof value==='boolean'?query.get(key)==='true':query.get(key):value]));
}
