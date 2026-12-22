import {Circle,CircleCheck,Loader,Clock,Unplug,CircleAlert} from 'lucide';
import {Spring,SPRING_PRESETS,buildPlan,resampleIcon,interpPolar,allocOutputs,serialize} from 'morphicons';
import {writeFileSync,readFileSync} from 'node:fs';
const lines=[];
for(const icon of [CircleCheck,Loader,Clock,Unplug,CircleAlert]){
 const plan=buildPlan(resampleIcon(Circle,48),resampleIcon(icon,48)),out=allocOutputs(plan);
 const spring=new Spring(),{k,c}=SPRING_PRESETS.snappy;spring.config(k,c);spring.start();
 for(let i=0;i<=30;i++){
  interpPolar(plan,i===30?1:spring.x,out);
  lines.push(serialize(out,plan.items.map(x=>x.closed)));spring.step(1/60);
 }
}
writeFileSync('Client/icons.frames',lines.join('\n'));
writeFileSync('Client/icons.LICENSE',['morphicons','lucide'].map(name=>name+'\n'+readFileSync('Packaging/node_modules/'+name+'/LICENSE','utf8')).join('\n'));
