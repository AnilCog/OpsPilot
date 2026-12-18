import { useCallback,useEffect,useRef,useState } from 'react';
import { listReleases } from '../services/releaseService';
import { getTasks,getMembers } from '../services/taskService';
import { listRecords } from '../services/recordService';
export function useReleaseList(filters){
 const [state,setState]=useState({records:[],loading:true,error:''});const latest=useRef(filters);const version=useRef(0);
 const reload=useCallback(async()=>{const id=++version.current;setState(s=>({...s,loading:true,error:''}));try{const records=await listReleases(latest.current);if(id===version.current)setState({records,loading:false,error:''});}catch(err){if(id===version.current)setState({records:[],loading:false,error:err.message});}},[]);
 useEffect(()=>{latest.current=filters;reload();return()=>{version.current++;};},[filters,reload]);return {...state,reload};
}
export function useReleaseReferences(projectId){
 const [state,setState]=useState({members:[],tasks:[],issues:[],risks:[],loading:false,error:''});const [revision,setRevision]=useState(0);
 useEffect(()=>{let active=true;setState({members:[],tasks:[],issues:[],risks:[],loading:!!projectId,error:''});if(!projectId)return;
 Promise.all([getMembers(projectId),getTasks({projectId}),listRecords('issues',{projectId,includeClosed:true}),listRecords('risks',{projectId,includeClosed:true})]).then(([members,tasks,issues,risks])=>{if(active)setState({members,tasks,issues,risks,loading:false,error:''});}).catch(err=>{if(active)setState({members:[],tasks:[],issues:[],risks:[],loading:false,error:err.message});});return()=>{active=false;};},[projectId,revision]);return {...state,reload:()=>setRevision(r=>r+1)};
}
export function validEvidence(value,required=false){const links=value.split(/\r?\n/).map(v=>v.trim()).filter(Boolean);if(!links.length)return !required;if(links.length>5)return false;return links.every(link=>{try{const url=new URL(link);return url.protocol==='https:'&&!url.username&&!url.password;}catch{return false;}});}
