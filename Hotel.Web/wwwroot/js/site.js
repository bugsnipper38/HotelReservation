const message=document.querySelector('[data-etat-email]');
if(message){
    async function verifier(){
        try{
            const response=await fetch(message.dataset.etatEmail,{cache:'no-store'});
            if(!response.ok)return;
            const {statut}=await response.json();
            if(statut==='Envoye'){message.textContent='Le bon de réservation a été envoyé par email.';return;}
            if(statut==='Echec'){message.textContent="Réservation créée, l'email n'a pas pu être envoyé";return;}
        }catch{}
        setTimeout(verifier,3000);
    }
    verifier();
}
for(const form of document.querySelectorAll('form.recherche')){
    const debut=form.querySelector('[name=Arrivee]'),fin=form.querySelector('[name=Depart]');
    if(!debut||!fin)continue;
    function dates(){fin.setCustomValidity(fin.value && fin.value<=debut.value?'Le départ doit suivre l’arrivée.':'');}
    debut.addEventListener('input',dates);fin.addEventListener('input',dates);dates();
}
