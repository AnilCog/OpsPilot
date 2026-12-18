// @vitest-environment jsdom
import { afterEach,beforeEach,expect,test,vi } from 'vitest';
import { cleanup,render,screen,within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import '@testing-library/jest-dom/vitest';
import StorageExamples,{COOKIE_NAME,PREFERENCE_KEY,clearPracticePreferences,readPracticePreferences,savePracticePreference} from './StorageExamples';
beforeEach(()=>{window.history.replaceState({},'','/learning');clearPracticePreferences();});
afterEach(()=>{cleanup();vi.restoreAllMocks();clearPracticePreferences();window.localStorage.removeItem('unrelated');window.sessionStorage.removeItem('unrelated');document.cookie='unrelated-test=; Max-Age=0; Path=/';window.history.replaceState({},'','/');});
test.each([['Save demo cookie','cookie'],['Save local preference','local'],['Save tab preference','session']])('%s persists only the non-sensitive whitelisted value',async(button,kind)=>{
 render(<StorageExamples/>);await userEvent.selectOptions(screen.getByLabelText('Practice density'),'compact');await userEvent.click(screen.getByRole('button',{name:button}));expect(readPracticePreferences()[kind]).toBe('compact');expect(screen.getByRole('status')).toHaveTextContent('Non-sensitive preference saved');
});
test('cookie uses learning path, limited lifetime and SameSite rather than an API cookie',()=>{
 const setter=vi.spyOn(document,'cookie','set');savePracticePreference('cookie','compact');expect(setter).toHaveBeenCalledWith(`${COOKIE_NAME}=compact; Max-Age=3600; Path=/learning; SameSite=Strict`);expect(document.cookie).toContain(`${COOKIE_NAME}=compact`);window.history.replaceState({},'','/api');expect(document.cookie).not.toContain(COOKIE_NAME);window.history.replaceState({},'','/learning');
});
test('reload-style remount retains browser preferences while no Redux/server persistence is involved',()=>{
 savePracticePreference('local','compact');savePracticePreference('session','comfortable');const view=render(<StorageExamples/>);view.unmount();render(<StorageExamples/>);const table=screen.getByRole('table',{name:'Non-sensitive practice preferences'});expect(within(table).getByRole('rowheader',{name:'localStorage'}).parentElement).toHaveTextContent('compact');expect(within(table).getByRole('rowheader',{name:'sessionStorage'}).parentElement).toHaveTextContent('comfortable');
});
test('clear removes only learning keys/cookie and preserves unrelated data',async()=>{
 localStorage.setItem('unrelated','keep');sessionStorage.setItem('unrelated','keep-tab');document.cookie='unrelated-test=keep; Path=/';savePracticePreference('local','compact');savePracticePreference('session','compact');savePracticePreference('cookie','compact');render(<StorageExamples/>);await userEvent.click(screen.getByRole('button',{name:'Clear learning preferences'}));expect(readPracticePreferences()).toMatchObject({cookie:'Not set',local:'Not set',session:'Not set'});expect(localStorage.getItem('unrelated')).toBe('keep');expect(sessionStorage.getItem('unrelated')).toBe('keep-tab');expect(document.cookie).toContain('unrelated-test=keep');
});
test('free-form values, unknown storage types and poisoned saved values are not accepted',()=>{
 expect(()=>savePracticePreference('local','arbitrary-sensitive-value')).toThrow('Choose');expect(()=>savePracticePreference('other','compact')).toThrow('Unsupported');localStorage.setItem(PREFERENCE_KEY,'unexpected content');expect(readPracticePreferences().local).toBe('Not set');
});
test('blocked storage shows an error and does not announce successful save',async()=>{
 render(<StorageExamples/>);vi.spyOn(Storage.prototype,'setItem').mockImplementation(()=>{throw new Error('Blocked');});await userEvent.click(screen.getByRole('button',{name:'Save local preference'}));expect(screen.getByRole('alert')).toHaveTextContent('blocked or unavailable');expect(screen.queryByText('Non-sensitive preference saved.')).not.toBeInTheDocument();
});
test('blocked cookie writes are detected',()=>{
 vi.spyOn(document,'cookie','set').mockImplementation(()=>{});expect(()=>savePracticePreference('cookie','compact')).toThrow('blocked');
});
