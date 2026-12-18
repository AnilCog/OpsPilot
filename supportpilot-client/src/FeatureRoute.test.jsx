// @vitest-environment jsdom
import { lazy, useState } from 'react';
import { afterEach,beforeEach,expect,test,vi } from 'vitest';
import { act,cleanup,render,screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import '@testing-library/jest-dom/vitest';
import { Link,MemoryRouter,Route,Routes,useLocation } from 'react-router-dom';
import FeatureRoute from './FeatureRoute';
const auth=vi.hoisted(()=>({user:{roles:['Tester']},loading:false}));
vi.mock('./auth/AuthContext',()=>({useAuth:()=>auth}));
beforeEach(()=>{auth.user={roles:['Tester']};auth.loading=false;vi.spyOn(window,'scrollTo').mockImplementation(()=>{});vi.spyOn(console,'error').mockImplementation(()=>{});});afterEach(()=>{cleanup();vi.restoreAllMocks();});
function Harness({children,roles=['Tester']}){return <MemoryRouter><Routes><Route path="/" element={<FeatureRoute roles={roles} label="practice feature">{children}</FeatureRoute>}/><Route path="/login" element={<h1>Sign in</h1>}/></Routes></MemoryRouter>;}
test('authenticated lazy route has a real Suspense fallback and resolves loaded content',async()=>{
 let resolve;const loader=vi.fn(()=>new Promise(r=>{resolve=r;}));const Page=lazy(loader);render(<Harness><Page/></Harness>);expect(screen.getByRole('status')).toHaveTextContent('Loading practice feature');await act(async()=>resolve({default:()=> <h1>Loaded feature</h1>}));expect(await screen.findByRole('heading',{name:'Loaded feature'})).toBeInTheDocument();expect(loader).toHaveBeenCalledTimes(1);
});
test('anonymous visitors do not invoke the protected lazy loader',async()=>{
 auth.user=null;const loader=vi.fn(()=>Promise.resolve({default:()=> <p>Private</p>}));const Page=lazy(loader);render(<Harness><Page/></Harness>);await screen.findByRole('heading',{name:'Sign in'});expect(loader).not.toHaveBeenCalled();
});
test('wrong-role visitors do not invoke the protected lazy loader',async()=>{
 const loader=vi.fn(()=>Promise.resolve({default:()=> <p>Private</p>}));const Page=lazy(loader);render(<Harness roles={['Admin']}><Page/></Harness>);expect(screen.getByRole('heading',{name:'Access denied'})).toBeInTheDocument();expect(loader).not.toHaveBeenCalled();
});
test('session restoration finishes before a feature starts loading',async()=>{
 auth.loading=true;const loader=vi.fn(()=>Promise.resolve({default:()=> <h1>Restored feature</h1>}));const Page=lazy(loader);const view=render(<Harness><Page/></Harness>);expect(screen.getByRole('status')).toHaveTextContent('Checking your session');expect(loader).not.toHaveBeenCalled();auth.loading=false;view.rerender(<Harness><Page/></Harness>);await screen.findByRole('heading',{name:'Restored feature'});expect(loader).toHaveBeenCalledTimes(1);
});
test('failed lazy import supplies recovery without exposing an error payload',async()=>{
 const Page=lazy(()=>Promise.reject(new Error('Private chunk diagnostic')));render(<Harness><Page/></Harness>);await screen.findByRole('heading',{name:'Page unavailable'});expect(screen.getByRole('button',{name:'Reload page'})).toBeInTheDocument();expect(screen.queryByText('Private chunk diagnostic')).not.toBeInTheDocument();expect(screen.getByRole('link',{name:'Return to projects'})).toHaveAttribute('href','/projects');
});
test('a descendant render failure is contained and navigation starts a fresh boundary',async()=>{
 function Broken(){throw new Error('Intentional test render failure');}
 render(<MemoryRouter><Link to="/healthy">Recover by navigation</Link><Routes><Route path="/" element={<FeatureRoute label="broken"><Broken/></FeatureRoute>}/><Route path="/healthy" element={<FeatureRoute label="healthy"><h1>Healthy route</h1></FeatureRoute>}/></Routes></MemoryRouter>);await screen.findByRole('heading',{name:'Page unavailable'});await userEvent.click(screen.getByRole('link',{name:'Recover by navigation'}));expect(screen.getByRole('heading',{name:'Healthy route'})).toBeInTheDocument();
});

test('query-only drill-down remounts feature filters without reloading the shell', async () => {
 function FilterPage() {
  const location = useLocation();
  const [initialSearch] = useState(location.search);
  return <p>Applied scope: {initialSearch}</p>;
 }
 render(<MemoryRouter initialEntries={['/?projectId=1']}><Link to="/?projectId=2">Scope project two</Link><Routes><Route path="/" element={<FeatureRoute label="scope"><FilterPage /></FeatureRoute>} /></Routes></MemoryRouter>);
 expect(screen.getByText('Applied scope: ?projectId=1')).toBeInTheDocument();
 await userEvent.click(screen.getByRole('link', { name: 'Scope project two' }));
 expect(screen.getByText('Applied scope: ?projectId=2')).toBeInTheDocument();
});

test('loaded page receives focus, a descriptive browser title and scroll reset', async () => {
 render(<Harness><h1>Accessible tasks</h1></Harness>);
 const heading = await screen.findByRole('heading', { name: 'Accessible tasks' });
 expect(heading).toHaveFocus();
 expect(document.title).toBe('Accessible tasks | OpsPilot');
 expect(window.scrollTo).toHaveBeenCalledWith({ top: 0, left: 0, behavior: 'instant' });
});

test('workspace navigation resets the content scroller instead of scrolling the document', () => {
 render(<Harness><main><header><h1>Tasks page</h1></header><div className="page-scroll" role="region" aria-label="Tasks content" tabIndex={0} ref={node => { if (node) { node.scrollTop = 120; node.scrollLeft = 40; } }}>Task list</div></main></Harness>);
 const region = screen.getByRole('region', { name: 'Tasks content' });
 expect(region.scrollTop).toBe(0);
 expect(region.scrollLeft).toBe(0);
 expect(window.scrollTo).not.toHaveBeenCalled();
 expect(screen.getByRole('heading', { name: 'Tasks page' })).toHaveFocus();
});
