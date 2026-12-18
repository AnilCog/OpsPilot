import { useCallback,useEffect,useRef,useState } from 'react';
import { getDashboard } from '../services/dashboardService';
export function useDashboard(filters){
 const [state,setState]=useState({data:null,loading:true,error:''});const latest=useRef(filters);const version=useRef(0);
 const reload=useCallback(async()=>{const id=++version.current;setState({data:null,loading:true,error:''});try{const data=await getDashboard(latest.current);if(id===version.current)setState({data,loading:false,error:''});}catch(err){if(id===version.current)setState({data:null,loading:false,error:err.message});}},[]);
 useEffect(()=>{latest.current=filters;reload();return()=>{version.current++;};},[filters,reload]);return {...state,reload};
}
