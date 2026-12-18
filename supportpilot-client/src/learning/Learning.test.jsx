import { MemoryRouter } from 'react-router-dom';
// @vitest-environment jsdom
import { afterEach,beforeEach,expect,test,vi } from 'vitest';
import { cleanup,render,screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import '@testing-library/jest-dom/vitest';
import { Provider } from 'react-redux';
import LearningPage,{LearningWorkspace} from './LearningPage';
import { TOPICS,createLearningStore,selectTopic,markPracticed,resetLearning } from './learningStore';
import DebugExamples from './DebugExamples';
vi.mock('../auth/AuthContext',()=>({useAuth:()=>({user:{id:'tester',roles:['Tester']}})}));
beforeEach(()=>{vi.spyOn(console,'error').mockImplementation(()=>{});});afterEach(()=>{cleanup();vi.restoreAllMocks();});
test('Redux sibling navigator/summary/panel share only client learning flags',async()=>{
 const store=createLearningStore();render(<Provider store={store}><LearningWorkspace/></Provider>);await userEvent.click(screen.getByRole('button',{name:'10. StateManagementUsingReduxWithReduxToolkit'}));await userEvent.click(screen.getByRole('button',{name:'Mark Redux practice complete'}));expect(screen.getByText('Practiced 1 of 14 topics')).toBeInTheDocument();expect(screen.getByLabelText('Practiced topic 10')).toBeChecked();expect(store.getState()).toEqual({learning:{selected:10,practiced:{10:true}}});await userEvent.click(screen.getByRole('button',{name:'Reset practice checklist'}));expect(screen.getByText('Practiced 0 of 14 topics')).toBeInTheDocument();
});
test('store guards topic IDs and flags and uses immutable reducer updates',()=>{
 const store=createLearningStore();const before=store.getState();store.dispatch(markPracticed({id:3,done:true}));expect(before.learning.practiced).toEqual({});expect(store.getState().learning.practiced).toEqual({3:true});store.dispatch(selectTopic(15));store.dispatch(markPracticed({id:0,done:true}));store.dispatch(markPracticed({id:4,done:'yes'}));expect(store.getState().learning.selected).toBe(1);expect(store.getState().learning.practiced).toEqual({3:true});store.dispatch(resetLearning());expect(store.getState()).toEqual(before);
});
test('learning route remount gets a fresh store rather than persisting user/server data',async()=>{
 const view=render(<MemoryRouter><LearningPage/></MemoryRouter>);await userEvent.click(screen.getByLabelText('Practiced topic 1'));expect(screen.getByText('Practiced 1 of 14 topics')).toBeInTheDocument();view.unmount();render(<MemoryRouter><LearningPage/></MemoryRouter>);expect(screen.getByText('Practiced 0 of 14 topics')).toBeInTheDocument();
});
test.each(TOPICS.map((name,index)=>[index+1,name]))('topic %s has an actual navigable demonstration: %s',async(id,name)=>{
 render(<MemoryRouter><LearningPage/></MemoryRouter>);await userEvent.click(screen.getByRole('button',{name:`${id}. ${name}`}));expect(screen.getByRole('heading',{name:`Topic ${id}: ${name}`})).toBeInTheDocument();expect(screen.getByRole('button',{name:`${id}. ${name}`})).toHaveAttribute('aria-pressed','true');
});
test('intentional render error is caught locally and reset restores the healthy preview',async()=>{
 render(<DebugExamples/>);await userEvent.click(screen.getByRole('button',{name:'Trigger practice render error'}));expect(screen.getByRole('alert')).toHaveTextContent('Intentional practice render failure');await userEvent.click(screen.getByRole('button',{name:'Reset practice preview'}));expect(screen.getByText('Practice preview is healthy.')).toBeInTheDocument();
});
test.each(['200','400','401','403','500'])('response simulation %s never calls the real API or changes authorization',async(status)=>{
 const fetch=vi.fn();vi.stubGlobal('fetch',fetch);render(<DebugExamples/>);await userEvent.selectOptions(screen.getByLabelText('Simulated response'),status);await userEvent.click(screen.getByRole('button',{name:'Run response simulation'}));await screen.findByText(status==='200'?'Simulated preview succeeded.':`Simulated ${status}: inspect status, input and state. Real authentication is unchanged.`);expect(fetch).not.toHaveBeenCalled();vi.unstubAllGlobals();
});

test('changing the next simulated status preserves the completed result announcement until rerun', async () => {
  render(<DebugExamples/>);
  await userEvent.selectOptions(screen.getByLabelText('Simulated response'),'500');
  await userEvent.click(screen.getByRole('button',{name:'Run response simulation'}));
  expect(await screen.findByRole('alert')).toHaveTextContent('Simulated 500');
  await userEvent.selectOptions(screen.getByLabelText('Simulated response'),'200');
  expect(screen.getByRole('alert')).toHaveTextContent('Simulated 500');
  await userEvent.click(screen.getByRole('button',{name:'Run response simulation'}));
  expect(await screen.findByRole('status')).toHaveTextContent('Simulated preview succeeded');
  expect(screen.queryByRole('alert')).not.toBeInTheDocument();
});
