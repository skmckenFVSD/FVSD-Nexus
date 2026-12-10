import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'
const source=await readFile(new URL('../src/planModuleGroups.ts',import.meta.url),'utf8')
const compiled=ts.transpileModule(source,{compilerOptions:{target:ts.ScriptTarget.ES2023,module:ts.ModuleKind.ESNext}}).outputText
const { groupPlanModules }=await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)
const module=(id,group,order,sort)=>({id,name:id,moduleGrouping:group,moduleGroupingOrder:order,sortOrder:sort})
test('section sort order determines groups and children instead of choice values or group names',()=>{
 const rows=[module('Writing','Literacy',2,13),module('Intervention',null,null,5),module('Math','Numeracy',3,14),module('Details','General',1,1),module('Reading','Literacy',2,7)]
 const groups=groupPlanModules(rows)
 assert.deepEqual(groups.map(group=>group.name),['General','Ungrouped','Literacy','Numeracy'])
 assert.deepEqual(groups[2].modules.map(item=>item.id),['Reading','Writing'])
 assert.deepEqual(rows.map(item=>item.id),['Writing','Intervention','Math','Details','Reading'])
})
test('only supplied navigation modules appear, with unassigned definitions retained',()=>{
 const groups=groupPlanModules([module('Goals','General',1,6),module('Other','',null,5)])
 assert.equal(groups.length,2)
 assert.equal(groups[0].name,'Ungrouped')
 assert.deepEqual(groupPlanModules([]),[])
})

test('hierarchical order resets item numbers in each module and handles numeric segments',()=>{
 const row=(id,group,choice,key)=>({...module(id,group,choice,2147483647),sortOrderKey:key})
 const groups=groupPlanModules([
  row('A later item','Z first group',90,'01-10'),
  row('Z first item','Z first group',90,'01-02'),
  row('A second group','A second group',1,'02-01'),
  row('Large item','A second group',1,'02-100'),
  row('Small item','A second group',1,'02-9'),
  row('Unknown','Unknown',0,'invalid'),
 ])
 assert.deepEqual(groups.map(g=>g.name),['Z first group','A second group','Unknown'])
 assert.deepEqual(groups[0].modules.map(m=>m.sortOrderKey),['01-02','01-10'])
 assert.deepEqual(groups[1].modules.map(m=>m.sortOrderKey),['02-01','02-9','02-100'])
})

test('zero-padded equivalents use a name tie-break and missing orders remain last',()=>{
 const groups=groupPlanModules([
  {...module('Z','One',1,2147483647),sortOrderKey:'1-2'},
  {...module('A','One',1,2147483647),sortOrderKey:'01-02'},
  module('Missing','One',1,2147483647),
  module('Legacy','One',1,0),
 ])
 assert.deepEqual(groups[0].modules.map(m=>m.name),['Legacy','A','Z','Missing'])
})
