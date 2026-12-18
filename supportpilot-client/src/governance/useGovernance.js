import { useCallback, useEffect, useRef, useState } from 'react';
import { listReviews } from '../services/governanceService';
import { getTasks, getMembers } from '../services/taskService';
import { listRecords } from '../services/recordService';
export function useGovernanceList(filters) {
  const [state,setState]=useState({records:[],loading:true,error:''}); const version=useRef(0); const latest=useRef(filters);
  const reload=useCallback(async()=>{const id=++version.current;setState(s=>({...s,loading:true,error:''}));try{const records=await listReviews(latest.current);if(id===version.current)setState({records,loading:false,error:''});}catch(err){if(id===version.current)setState({records:[],loading:false,error:err.message});}},[]);
  useEffect(()=>{latest.current=filters;reload();return()=>{version.current++;};},[filters,reload]);
  return {...state,reload};
}
export function useGovernanceReferences(projectId) {
  const [state,setState]=useState({members:[],tasks:[],issues:[],risks:[],loading:false,error:''});const [revision,setRevision]=useState(0);
  useEffect(()=>{let active=true;setState({members:[],tasks:[],issues:[],risks:[],loading:!!projectId,error:''});if(!projectId)return;
    Promise.all([getMembers(projectId),getTasks({projectId}),listRecords('issues',{projectId}),listRecords('risks',{projectId})]).then(([members,tasks,issues,risks])=>{if(active)setState({members,tasks,issues,risks,loading:false,error:''});}).catch(err=>{if(active)setState({members:[],tasks:[],issues:[],risks:[],loading:false,error:err.message});});return()=>{active=false;};
  },[projectId,revision]);return {...state,reload:()=>setRevision(r=>r+1)};
}
